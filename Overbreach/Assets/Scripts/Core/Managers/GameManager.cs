using System;
using System.Collections.Generic;
using Audio;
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

        private Realtime              _realtime;
        private LobbyManager          _lobbyManager;
        private MatchManager          _matchManager;
        private UIManager             _uiManager;
        private EconomyManager        _economyManager;
        private NarratorManager       _narrator;
        private UserDataManager       _userDataManager;
        private GameplayRewardSystem  _rewardSystem;
        private MatchStatisticManager _statisticManager;
        private GameContentRegistry   _contentRegistry;

        private bool     _isCharacterSpawned = false;
        private bool     _isSpawning         = false;
        private MapIntro _intro;
        private bool     _countdownStarted;

        private CharacterCore _localCharacter;
        public Team LocalPlayerTeam { get; private set; }

        [Inject]
        public void Construct(
            LobbyManager          lobbyManager,     MatchManager         matchManager,   Realtime        realtimeInstance,
            UIManager             uiManager,        EconomyManager       economyManager, NarratorManager narrator,
            UserDataManager       userDataManager,  GameplayRewardSystem rewardSystem,
            MatchStatisticManager statisticManager, GameContentRegistry  contentRegistry)
        {
            _lobbyManager     = lobbyManager;
            _matchManager     = matchManager;
            _realtime         = realtimeInstance;
            _uiManager        = uiManager;
            _economyManager   = economyManager;
            _narrator         = narrator;
            _userDataManager  = userDataManager;
            _rewardSystem     = rewardSystem;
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
            bool isVictory = winningTeam == LocalPlayerTeam;
            _narrator.QueueAnnouncement(isVictory ? SoundType.Narrator_OnVictory : SoundType.Narrator_OnDefeat, true);

            int oldLevel = _userDataManager.ProgressData.Level;
            int oldXP    = _userDataManager.ProgressData.XP;

            // 1. Ödülleri PlayFab'e işle
            if(_rewardSystem != null)
                _rewardSystem.ProcessMatchEndRewards(winningTeam, LocalPlayerTeam);

            int newLevel = _userDataManager.ProgressData.Level;
            int newXP    = _userDataManager.ProgressData.XP;

            var endPage = _uiManager.GetPage<EndGamePage>(UIPageType.EndGame);
            if(endPage != null)
            {
                // 2. Dinamik İstatistikleri Çek
                uint localId = (uint)_realtime.clientID;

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

                // KDA ve Altını StatisticManager'dan al (Eğer sahnede varsa)
                int kills    = 0, deaths = 0, assists = 0;
                int teamGold = 0;

                if(_statisticManager != null)
                {
                    var stats = _statisticManager.GetStatsForPlayer(localId);
                    kills   = stats.Kills;
                    deaths  = stats.Deaths;
                    assists = stats.Assists;

                    teamGold = (LocalPlayerTeam == Team.Blue) ? _economyManager.TotalEarnedBlueGold : _economyManager.TotalEarnedRedGold;
                }

                // 3. UI İçin Gösterge Değerlerini Hesapla
                // NX gösterimi CloudScript'teki formülle aynı olmalı (Kazanana 100, Kaybedene 50 girmiştik).
                int displayNX = isVictory ? 100 : 50;
                int displayXP = 250;

                float oldXpPercentage = ((float)oldXP / (oldLevel * 1000)) * 100f;
                float newXpPercentage = ((float)newXP / (newLevel * 1000)) * 100f;

                // 4. Arayüzü Tetikle
                endPage.ShowResult(
                    winningTeam, LocalPlayerTeam,
                    pName, pSprite,
                    kills, deaths, assists,
                    _localCharacter != null ? _localCharacter.Perks?.Level ?? 1 : 1, teamGold,
                    displayNX, displayXP,
                    oldLevel, newLevel, oldXpPercentage, newXpPercentage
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

        private void SpawnPlayer(int classIndex, Team teamToAssign, uint clientId)
        {
            if(classIndex < 0 || classIndex >= availableClasses.Count) return;

            var selectedClass = availableClasses[classIndex];

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtime
                          };

            var spawnPos = GetSpawnPointPosition(teamToAssign, clientId);
            var spawnRot = GetSpawnRotation(teamToAssign, clientId);

            var playerObj = Realtime.Instantiate("Character/" + selectedClass.Prefab.name, spawnPos, spawnRot, options);

            var cc = playerObj.GetComponent<CharacterController>();
            if(cc != null)
            {
                cc.enabled                   = false;
                playerObj.transform.position = spawnPos;
                playerObj.transform.rotation = spawnRot;
                cc.enabled                   = true;
            }

            var netData = playerObj.GetComponent<PlayerSync>();
            if(netData != null) netData.SetInitialTeam(teamToAssign);

            var core = playerObj.GetComponent<CharacterCore>();
            if(core != null)
            {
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
            }

            Cursor.lockState = CursorLockMode.Locked;

            _isCharacterSpawned = true;

            Debug.Log($"<color=green>[Spawn Success]</color> {selectedClass.NameKey} ({playerObj.name}) takımı için ({teamToAssign}) oluşturuldu.");

            if(_realtime.clientID == 0 && _matchManager.CurrentState == MatchState.Syncing)
                _matchManager.ChangeState(MatchState.Warmup);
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
                if(player.RealtimeView.isOwnedLocallySelf)
                    player.StateMachine?.EnableInput();
            }
        }

        private int GetPlayerTeamIndex(Team team, uint clientId)
        {
            if(_lobbyManager == null || _lobbyManager.AllPlayers == null) return 0;

            int index = 0;
            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                if(kvp.Value.teamID == (int)team)
                {
                    if(kvp.Key == clientId) return index;
                    index++;
                }
            }
            return 0;
        }

        public Vector3 GetSpawnPointPosition(Team team, uint clientId)
        {
            var targetSpawns = team == Team.Blue ? blueTeamSpawnPoints : redTeamSpawnPoints;
            if(targetSpawns == null || targetSpawns.Count == 0) return Vector3.zero;

            int teamIndex  = GetPlayerTeamIndex(team, clientId);
            int spawnIndex = teamIndex % targetSpawns.Count;
            return targetSpawns[spawnIndex].position;
        }

        public Quaternion GetSpawnRotation(Team team, uint clientId)
        {
            var targetSpawns = team == Team.Blue ? blueTeamSpawnPoints : redTeamSpawnPoints;
            if(targetSpawns == null || targetSpawns.Count == 0) return Quaternion.identity;

            int teamIndex  = GetPlayerTeamIndex(team, clientId);
            int spawnIndex = teamIndex % targetSpawns.Count;
            return targetSpawns[spawnIndex].rotation;
        }
    }
}
