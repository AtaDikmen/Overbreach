using System;
using System.Collections.Generic;
using Audio;
using AI;
using Interfaces;
using Character;
using Character.Network;
using Core.Data;
using Enums;
using Normal.Realtime;
using UnityEngine;
using VContainer;
using Cysharp.Threading.Tasks;
using Nexus;
using UI;
using UI.Pages;

namespace Core.Managers
{
    public class GameManager : MonoBehaviour
    {
        [Header("Class Configuration")]
        [SerializeField] private List<CharacterClassData> availableClasses;

        [Header("Spawn Settings")]
        [SerializeField] private List<Transform> blueTeamSpawnPoints;
        [SerializeField] private List<Transform> redTeamSpawnPoints;

        [Header("Base (Nexus) Settings")]
        [SerializeField] private GameObject blueNexusPrefab;
        [SerializeField] private GameObject redNexusPrefab;
        [SerializeField] private Transform  blueNexusSpawnPoint;
        [SerializeField] private Transform  redNexusSpawnPoint;

        [Header("Gizmos")]
        [SerializeField] private bool showSpawnGizmos = true;
        [Range(0.01f, 5f)]
        [SerializeField] private float gizmoSphereRadius = 0.5f;
        [SerializeField] private Color blueSpawnColor  = new Color(0.2f, 0.6f, 1f, 0.9f);
        [SerializeField] private Color redSpawnColor   = new Color(1f, 0.2f, 0.2f, 0.9f);
        [SerializeField] private Color nexusSpawnColor = new Color(1f, 0.5f, 0.2f, 0.9f);

        public event Action<CharacterCore> OnLocalPlayerSpawned;
        [Inject] private AudioPoolManager  _audioPool;

        private MinionPool                         _minions;
        private IWaypointService                   _routes;
        private Core.Systems.GameplayActionManager _actions;
        private Realtime                           _realtime;
        private LobbyManager                       _lobbyManager;
        private MatchManager                       _matchManager;
        private UIManager                          _uiManager;
        private EconomyManager                     _economyManager;
        private NarratorManager                    _narrator;
        private UserDataManager                    _userDataManager;
        private bool                               _resultHandled;
        private MatchStatisticManager              _statisticManager;
        private GameContentRegistry                _contentRegistry;

        private bool     _isCharacterSpawned = false;
        private bool     _isSpawning         = false;
        private MapIntro _intro;
        private bool     _countdownStarted;

        private CharacterCore _localCharacter;
        public  Team          LocalPlayerTeam { get; private set; }

        [Inject]
        public void Construct(
            LobbyManager                       lobbyManager, MatchManager   matchManager,   Realtime        realtimeInstance,
            UIManager                          uiManager,    EconomyManager economyManager, NarratorManager narrator,
            UserDataManager                    userDataManager,
            MatchStatisticManager              statisticManager, GameContentRegistry contentRegistry, IWaypointService routes,
            Core.Systems.GameplayActionManager actions,          MinionPool          minions)
        {
            _minions          = minions;
            _routes           = routes;
            _actions          = actions;
            _lobbyManager     = lobbyManager;
            _matchManager     = matchManager;
            _realtime         = realtimeInstance;
            _uiManager        = uiManager;
            _economyManager   = economyManager;
            _narrator         = narrator;
            _userDataManager  = userDataManager;
            _statisticManager = statisticManager;
            _contentRegistry  = contentRegistry;
        }

        private void OnEnable()
        {
            if(_matchManager != null)
            {
                _matchManager.OnMatchStateChanged += HandleMatchStateChanged;
                _matchManager.OnGameEnded         += HandleGameEnded;
            }
        }

        private void OnDisable()
        {
            StopIntro();
            if(_matchManager != null)
            {
                _matchManager.OnMatchStateChanged -= HandleMatchStateChanged;
                _matchManager.OnGameEnded         -= HandleGameEnded;
            }
        }

        private void Start()
        {
            _userDataManager.InitializeAsync().Forget();

            // Eğer oyuncu odaya sonradan bağlanıyorsa veya sahneyi geç yüklediyse
            if(_matchManager != null)
            {
                var state = _matchManager.CurrentState;
                if(state is MatchState.Loading or MatchState.Syncing or MatchState.Warmup)
                    _intro = MapIntro.Create(gameObject, blueNexusSpawnPoint, redNexusSpawnPoint);

                if(state is MatchState.Syncing or MatchState.Warmup or MatchState.InGame)
                {
                    SpawnLocalPlayerAsync().Forget();
                }
            }
        }

        private void HandleMatchStateChanged(MatchState newState)
        {
            if(newState is not (MatchState.Loading or MatchState.Syncing or MatchState.Warmup))
                StopIntro();

            if(newState is MatchState.Syncing or MatchState.Warmup or MatchState.InGame)
            {
                SpawnLocalPlayerAsync().Forget();

                if(newState == MatchState.Syncing && _realtime != null && _realtime.clientID == 0)
                {
                    SpawnBasesNetworkedAsync().Forget();
                }

                if(newState == MatchState.InGame)
                {
                    if(_isCharacterSpawned && !_countdownStarted)
                        _uiManager.OpenPage(UIPageType.PlayerHUD);
                    EnableLocalPlayerInput();
                }
            }
        }

        private void StopIntro()
        {
            if(_intro == null) return;
            _intro.Stop();
            _intro = null;
        }

        private void Update()
        {
            if(_countdownStarted || _matchManager == null) return;
            var state = _matchManager.CurrentState;
            if(state is MatchState.Loading or MatchState.Syncing)
            {
                _intro?.ShowOverview();
                return;
            }
            if(state != MatchState.Warmup)
            {
                StopIntro();
                return;
            }

            float elapsed = _matchManager.WarmupElapsed;
            if(!_isCharacterSpawned || elapsed < MapIntro.Duration)
            {
                if(_isCharacterSpawned) _intro?.ShowTeamRoute(LocalPlayerTeam, elapsed);
                else _intro?.ShowOverview();
                return;
            }

            StopIntro();
            _countdownStarted = true;
            _uiManager.OpenPage(UIPageType.PlayerHUD);
            _narrator.QueueAnnouncement(SoundType.Narrator_OnStart);
            _uiManager.GetPage<PlayerHUDPage>(UIPageType.PlayerHUD)?.ShowCountdown(_matchManager);
        }

        private void HandleGameEnded(Team winningTeam)
        {
            if(_resultHandled) return;
            _resultHandled = true;
            bool isVictory = winningTeam == LocalPlayerTeam;
            _audioPool.Music.PlayResult(isVictory);
            _narrator.QueueAnnouncement(isVictory ? SoundType.Narrator_OnVictory : SoundType.Narrator_OnDefeat, true);

            uint localId = (uint)_realtime.clientID;
            var  stats   = _statisticManager.GetStatsForPlayer(localId);
            if(LocalPlayerTeam != Team.Neutral && winningTeam != Team.Neutral)
                _userDataManager.RecordMatchAsync(isVictory, stats).Forget();

            var endPage = _uiManager.GetPage<EndGamePage>(UIPageType.EndGame);
            if(endPage != null)
            {
                // Oyuncu ismini Lobiden al
                string pName   = "Bilinmeyen Oyuncu";
                Sprite pSprite = null;

                if(_lobbyManager != null && _lobbyManager.AllPlayers != null)
                {
                    foreach(var kvp in _lobbyManager.AllPlayers)
                    {
                        if(kvp.Key == localId)
                        {
                            pName = kvp.Value.playerName;

                            int classId = kvp.Value.classID;
                            if(_contentRegistry != null && classId >= 0 && classId < _contentRegistry.AllClasses.Length)
                                pSprite = _contentRegistry.AllClasses[classId].Icon;
                            break;
                        }
                    }
                }

                int teamGold = LocalPlayerTeam == Team.Blue ? _economyManager.TotalEarnedBlueGold : _economyManager.TotalEarnedRedGold;
                endPage.ShowResult(
                    winningTeam, LocalPlayerTeam,
                    pName, pSprite,
                    stats.Kills, stats.Deaths, stats.Assists,
                    _localCharacter != null ? _localCharacter.Perks?.Level ?? 1 : 1, teamGold
                );

                _uiManager.OpenPage(UIPageType.EndGame);
            }
        }

        private async UniTaskVoid SpawnLocalPlayerAsync()
        {
            if(_isCharacterSpawned || _isSpawning) return;
            _isSpawning = true;

            try
            {
                await UniTask.WaitUntil(() => _realtime != null && _realtime.connected && _realtime.room != null);
                await UniTask.WaitUntil(() => _lobbyManager != null && _lobbyManager.AllPlayers != null);

                uint localId = (uint)_realtime.clientID;

                foreach(var kvp in _lobbyManager.AllPlayers)
                {
                    if(kvp.Key == localId)
                    {
                        var myData    = kvp.Value;
                        var myTeam    = (Team)myData.teamID;
                        int myClassId = myData.classID;

                        SpawnPlayer(myClassId, myTeam, localId);
                        return;
                    }
                }

                SpawnPlayer(0, Team.Neutral, localId);
            }
            finally
            {
                _isSpawning = false;
            }
        }

        private void SpawnPlayer(int classIndex, Team teamToAssign, uint clientId, LaneType? botLane = null,
            BotTeamPlan              plan = null)
        {
            if(classIndex < 0 || classIndex >= availableClasses.Count)
            {
                if(botLane.HasValue) throw new ArgumentOutOfRangeException(nameof(classIndex), classIndex, "Unknown bot class.");
                return;
            }

            var selectedClass = availableClasses[classIndex];

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtime
                          };

            var spawnPos = GetSpawnPointPosition(teamToAssign, clientId);
            var spawnRot = GetSpawnRotation(teamToAssign, clientId);

            var playerObj = Realtime.Instantiate("Character/" + selectedClass.Prefab.name, spawnPos, spawnRot, options);

            if(!playerObj) throw new InvalidOperationException($"Could not spawn {selectedClass.Prefab.name}.");

            CharacterCore core;
            try
            {
                var cc = playerObj.GetComponent<CharacterController>();
                if(cc != null)
                {
                    cc.enabled = false;
                    playerObj.transform.SetPositionAndRotation(spawnPos, spawnRot);
                    cc.enabled = true;
                }

                var netData = playerObj.GetComponent<PlayerSync>();
                core = playerObj.GetComponent<CharacterCore>();
                if(!core || (botLane.HasValue && (!netData || netData.State == null)))
                    throw new InvalidOperationException($"Missing character or network state on {playerObj.name}.");
                if(netData) netData.SetInitialTeam(teamToAssign);

                if(botLane.HasValue)
                {
                    netData.State.botId = (int)clientId;
                    core.Initialize(selectedClass);
                    playerObj.AddComponent<HeroBot>().Initialize(core, _routes, botLane.Value, _matchManager, _economyManager,
                        teamToAssign == Team.Blue ? blueNexusSpawnPoint : redNexusSpawnPoint, _actions, plan);
                    return;
                }
            }
            catch when(botLane.HasValue)
            {
                Realtime.Destroy(playerObj);
                throw;
            }

            _localCharacter = core;
            core.Initialize(selectedClass);

            if(_matchManager.CurrentState != MatchState.InGame)
                core.StateMachine?.DisableInput();

            LocalPlayerTeam = teamToAssign;

            var hud = _uiManager.GetPage<PlayerHUDPage>(UIPageType.PlayerHUD);
            if(hud != null)
            {
                hud.Initialize(core, _economyManager);
                if(_matchManager.CurrentState == MatchState.InGame)
                    _uiManager.OpenPage(UIPageType.PlayerHUD);
            }

            OnLocalPlayerSpawned?.Invoke(core);

            Cursor.lockState = CursorLockMode.Locked;

            _isCharacterSpawned = true;

            Debug.Log($"<color=green>[Spawn Success]</color> {selectedClass.NameKey} ({playerObj.name}) takımı için ({teamToAssign}) oluşturuldu.");

            if(_realtime.clientID == 0 && _matchManager.CurrentState == MatchState.Syncing)
            {
                try
                {
                    SpawnBots();
                }
                finally
                {
                    _matchManager.ChangeState(MatchState.Warmup);
                }
            }
        }

        private void SpawnBots()
        {
            var bluePlan = new BotTeamPlan(Team.Blue, _routes, _minions);
            var redPlan  = new BotTeamPlan(Team.Red, _routes, _minions);
            _actions.RegisterBotPlan(Team.Blue, bluePlan);
            _actions.RegisterBotPlan(Team.Red, redPlan);
            int blue = 0, red = 0;
            foreach(var entry in _lobbyManager.AllPlayers)
            {
                if(!LobbyManager.IsBot(entry.Key)) continue;
                Team team    = (Team)entry.Value.teamID;
                int  ordinal = team == Team.Blue ? blue++ : red++;
                var  lane    = (ordinal % 3) switch { 0 => LaneType.Mid, 1 => LaneType.Top, _ => LaneType.Bottom };
                try
                {
                    SpawnPlayer(entry.Value.classID, team, entry.Key, lane,
                        team == Team.Blue ? bluePlan : redPlan);
                }
                catch(Exception error)
                {
                    Debug.LogException(new InvalidOperationException(
                        $"Bot spawn failed for {entry.Value.playerName} ({team}, class {entry.Value.classID}).", error), this);
                }
            }
        }

        private async UniTaskVoid SpawnBasesNetworkedAsync()
        {
            await UniTask.WaitUntil(() => _realtime != null && _realtime.connected && _realtime.room != null);

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient          = true,
                              destroyWhenOwnerLeaves = false,
                              useInstance            = _realtime
                          };

            if(blueNexusPrefab != null && blueNexusSpawnPoint != null)
            {
                var blueNexusObj = Realtime.Instantiate("Nexus/" + blueNexusPrefab.name, blueNexusSpawnPoint.position, blueNexusSpawnPoint.rotation, options);
                var blueNexus    = blueNexusObj.GetComponent<NexusController>();
                blueNexus?.InitializeNexus(Team.Blue);
            }

            if(redNexusPrefab != null && redNexusSpawnPoint != null)
            {
                var redNexusObj = Realtime.Instantiate("Nexus/" + redNexusPrefab.name, redNexusSpawnPoint.position, redNexusSpawnPoint.rotation, options);
                var redNexus    = redNexusObj.GetComponent<NexusController>();
                redNexus?.InitializeNexus(Team.Red);
            }
        }

        private void EnableLocalPlayerInput()
        {
            var myPlayer = FindObjectsByType<CharacterCore>(FindObjectsSortMode.None);
            foreach(var player in myPlayer)
            {
                if(player.IsLocalHuman)
                    player.StateMachine?.EnableInput();
            }
        }

        private int GetPlayerTeamIndex(Team team, uint clientId)
        {
            if(_lobbyManager == null) return 0;
            int seat = Array.IndexOf(LobbyManager.Seats(_lobbyManager.AllPlayers), (uint?)clientId);
            return seat < 0 ? 0 : seat % LobbyManager.TeamCapacity;
        }

        internal Transform GetTeamSpawn(Team team, uint clientId)
        {
            var spawns = team == Team.Blue ? blueTeamSpawnPoints : redTeamSpawnPoints;
            if(spawns == null || spawns.Count == 0) return null;
            return spawns[GetPlayerTeamIndex(team, clientId) % spawns.Count];
        }

        public Vector3 GetSpawnPointPosition(Team team, uint clientId) =>
            GetTeamSpawn(team, clientId)?.position ?? Vector3.zero;

        public Quaternion GetSpawnRotation(Team team, uint clientId) =>
            GetTeamSpawn(team, clientId)?.rotation ?? Quaternion.identity;
    }
}
