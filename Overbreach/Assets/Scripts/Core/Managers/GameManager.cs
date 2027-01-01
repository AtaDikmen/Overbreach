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
using Boss;
using TowerSystem;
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
            if(_lobbyManager.Returning && _matchManager.State != null)
                foreach(var pair in _matchManager.State.seats)
                {
                    var stats = _statisticManager.GetStatsForPlayer(pair.Key);
                    stats.Kills   = pair.Value.kills;
                    stats.Deaths  = pair.Value.deaths;
                    stats.Assists = pair.Value.assists;
                }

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
            if(_matchManager == null) return;
            if(_returning) return;
            MonitorHandoff();
            if(_returning) return;
            CheckAuthority();
            if(!_isCharacterSpawned && _lobbyManager.Returning && !_resultHandled) TryReclaim();
            if(_managing && !_resultHandled && _matchManager.CanSimulate) UpdateSeats();
            if(_isCharacterSpawned && !_resultHandled && _realtime.connected &&
               _matchManager.CurrentState is MatchState.Warmup or MatchState.InGame)
            {
                if(!IsPractice && !ReturnTicket.Available) ReturnTicket.Remember(_matchManager.State.matchToken);
                ObservePresence();
            }
            if(_countdownStarted) return;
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
            if(_returning || _resultHandled) return;
            _resultHandled = true;
            ReturnTicket.Clear();
            bool isVictory = winningTeam == LocalPlayerTeam;
            _audioPool.Music.PlayResult(isVictory);
            _narrator.QueueAnnouncement(isVictory ? SoundType.Narrator_OnVictory : SoundType.Narrator_OnDefeat, true);

            uint localId = _lobbyManager.LocalParticipant;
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
                        if(kvp.Key == _realtime.clientID)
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
            if(_isCharacterSpawned || _isSpawning || _lobbyManager.Returning) return;
            _isSpawning = true;

            try
            {
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
                if(!_realtime.connected || _matchManager.State == null) return;
                uint localId = _lobbyManager.LocalParticipant;
                if(_matchManager.State.seats.TryGetValue(localId, out var seat))
                    SpawnPlayer(seat.hero, (Team)seat.team, localId);
                else ExitMatch().Forget();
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
                              ownedByClient            = true,
                              destroyWhenOwnerLeaves   = false,
                              preventOwnershipTakeover = true,
                              useInstance              = _realtime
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
                if(!botLane.HasValue) netData.State.humanPlusOne = (int)clientId + 1;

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

            core.Initialize(selectedClass);
            AttachLocal(core, teamToAssign);
        }

        private void AttachLocal(CharacterCore core, Team teamToAssign)
        {
            _localCharacter = core;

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
            _lobbyManager.MarkSpawned();

        }

        private BotTeamPlan _bluePlan, _redPlan;
        private float       _nextSeatCheck;
        private float       _reclaimStarted = -1f;

        private void TryReclaim()
        {
            if(_reclaimStarted < 0f) _reclaimStarted = Time.unscaledTime;
            if(Time.unscaledTime - _reclaimStarted > MatchAuthorityManager.TimeoutSeconds)
            {
                ExitMatch().Forget();
                return;
            }
            var  state = _matchManager.State;
            uint id    = _lobbyManager.LocalParticipant;
            if(!_realtime.connected || state == null || !state.seats.TryGetValue(id, out var seat) ||
               seat.controller != _realtime.clientID) return;
            foreach(var hero in PlayerRegistry.Players)
            {
                if(!hero || !hero.IsInitialized || hero.Sync.State?.humanPlusOne != id + 1 ||
                   hero.RealtimeView.realtime != _realtime) continue;
                var view = hero.RealtimeView;
                if(view.ownerIDSelf == -1) view.RequestOwnershipOfSelfAndChildren();
                if(!view.isOwnedLocallySelf) return;
                // The stand-in owner can disconnect between authorizing the seat and releasing its avatar.
                hero.Sync.State.standIn = false;
                hero.RestorePerks(_economyManager.GetMatchXp(hero));
                hero.ResumeHuman();
                AttachLocal(hero, (Team)seat.team);
                return;
            }
        }

        private void UpdateSeats()
        {
            if(Time.unscaledTime < _nextSeatCheck) return;
            _nextSeatCheck = Time.unscaledTime + 0.2f;
            var state = _matchManager.State;
            foreach(var pair in state.seats)
            {
                var stats = _statisticManager.GetStatsForPlayer(pair.Key);
                pair.Value.kills   = stats.Kills;
                pair.Value.deaths  = stats.Deaths;
                pair.Value.assists = stats.Assists;
            }
            foreach(var hero in PlayerRegistry.Players)
            {
                if(!hero || !hero.IsInitialized || hero.RealtimeView.realtime != _realtime ||
                   hero.Sync.State is not { humanPlusOne: > 0 } avatar ||
                   !state.seats.TryGetValue((uint)hero.ParticipantId, out var seat)) continue;
                var view = hero.RealtimeView;
                if(_lobbyManager.Present(seat.controller))
                {
                    if(view.isOwnedLocallySelf && seat.controller != _realtime.clientID && avatar.standIn)
                    {
                        if(hero.TryGetComponent<HeroBot>(out var bot))
                        {
                            bot.enabled = false;
                            Destroy(bot);
                        }
                        hero.StateMachine.SetBotMovement(Vector2.zero);
                        avatar.standIn = false;
                        hero.RealtimeTransform.ClearOwnership();
                        view.ClearOwnership();
                    }
                    continue;
                }
                if(!MatchAuthorityManager.Claim(_realtime, view) || hero.GetComponent<HeroBot>()) continue;
                avatar.standIn = true;
                hero.RestorePerks(_economyManager.GetMatchXp(hero));
                hero.ResumeBot();
                bool blue = hero.PlayerTeam == Team.Blue;
                var  lane = (seat.position % 3) switch { 0 => LaneType.Mid, 1 => LaneType.Top, _ => LaneType.Bottom };
                hero.gameObject.AddComponent<HeroBot>().Initialize(hero, _routes, lane, _matchManager,
                    _economyManager, blue ? blueNexusSpawnPoint : redNexusSpawnPoint, _actions, blue ? _bluePlan : _redPlan);
            }
        }

        private bool  _returning, _showingHandoff;
        private float _waitingSince = -1f;

        private void MonitorHandoff()
        {
            var phase = _matchManager.CurrentState;
            if(_resultHandled || phase == MatchState.EndGame) return;
            bool waiting = !_realtime.connected || _lobbyManager.LeaderId < 0 ||
                           (phase == MatchState.Loading && _matchManager.StateElapsed > 32f) ||
                           (phase is MatchState.Syncing or MatchState.Warmup or MatchState.InGame &&
                            !_matchManager.SimulationReady(_lobbyManager.LeaderId));
            if(!waiting)
            {
                if(_showingHandoff)
                    _uiManager.GetPage<PlayerHUDPage>(UIPageType.PlayerHUD)?.ShowHandoff(false);
                _showingHandoff = false;
                _waitingSince   = -1f;
                return;
            }
            if(_waitingSince < 0) _waitingSince = Time.unscaledTime;
            if(!_showingHandoff && Time.unscaledTime - _waitingSince >= 0.25f)
            {
                _showingHandoff = true;
                _uiManager.GetPage<PlayerHUDPage>(UIPageType.PlayerHUD)?.ShowHandoff(true);
            }
            if(!_realtime.connected || Time.unscaledTime - _waitingSince >= MatchAuthorityManager.TimeoutSeconds)
                ExitMatch().Forget();
        }

        internal bool IsPractice => _realtime && _realtime.connected && _realtime.room.offlineMode;

        internal bool CanLeave => !_returning && !_resultHandled && _isCharacterSpawned &&
                                  _matchManager.CurrentState is MatchState.Warmup or MatchState.InGame;

        internal bool CanResume => !IsPractice && ReturnTicket.Available && _lobbyManager.HasOtherPlayer;

        private readonly HashSet<int> _substitutes = new();
        private          float        _nextPresenceCheck;
        private          bool         _presenceReady;

        private void ObservePresence()
        {
            if(IsPractice || Time.unscaledTime < _nextPresenceCheck) return;
            _nextPresenceCheck = Time.unscaledTime + 0.2f;
            foreach(var hero in PlayerRegistry.Players)
            {
                if(!hero || hero.RealtimeView.realtime != _realtime ||
                   hero.Sync.State is not { humanPlusOne: > 0 } avatar ||
                   hero.ParticipantId == _lobbyManager.LocalParticipant ||
                   !_matchManager.State.seats.TryGetValue((uint)hero.ParticipantId, out var seat)) continue;

                // During release there can be a gap with no owner. Wait for the returning player to be ready.
                bool changed = avatar.standIn
                    ? _substitutes.Add(hero.ParticipantId)
                    : hero.RealtimeView.ownerIDSelf == seat.controller && _lobbyManager.HasControl(seat.controller) &&
                      _substitutes.Remove(hero.ParticipantId);
                if(changed && _presenceReady)
                    _uiManager.GetPopUp<UI.PopUps.NotificationPopUp>(UIPopUpType.Notification)
                              ?.ShowPresence(seat.name, (Team)seat.team, !avatar.standIn);
            }
            _presenceReady = true;
        }

        internal void LeaveMatch()
        {
            if(!CanLeave) return;
            if(!CanResume) ReturnTicket.Clear();
            MainMenuManager.RetryRoom     = null;
            MainMenuManager.HandoffFailed = false;
            ExitMatch(true).Forget();
        }

        private async UniTaskVoid ExitMatch(bool voluntary = false)
        {
            if(_returning) return;
            _returning = true;
            bool retry = !voluntary && !_realtime.connected && !_lobbyManager.Returning && ReturnTicket.Available;
            if(_realtime.connected) _realtime.Disconnect();
            float deadline = Time.unscaledTime + 5f;
            await UniTask.WaitUntil(() => _realtime.disconnected || Time.unscaledTime >= deadline,
                cancellationToken: destroyCancellationToken);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
            if(retry) MainMenuManager.RetryRoom               = ReturnTicket.Room;
            else if(!voluntary) MainMenuManager.HandoffFailed = true;
            await UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("MainMenu").ToUniTask();
        }

        private          bool                  _managing;
        private          float                 _retryAt;
        private readonly HashSet<RealtimeView> _adopted = new();

        private void CheckAuthority()
        {
            if(!MatchAuthorityManager.IsHost(_realtime))
            {
                _managing = false;
                if(_adopted.Count > 0) _adopted.Clear();
                return;
            }
            var phase = _matchManager.CurrentState;
            if(_managing || !_isCharacterSpawned || Time.unscaledTime < _retryAt ||
               phase is not (MatchState.Syncing or MatchState.Warmup or MatchState.InGame)) return;
            if(phase == MatchState.Syncing && !_lobbyManager.AllReadyForSimulation(true) && _matchManager.StateElapsed < 12f) return;
            _retryAt = Time.unscaledTime + 0.5f;

            bool         blueBase = false, redBase = false;
            GuardianMech guardian = null;
            bool         waiting  = false;
            var          bots     = new Dictionary<int, CharacterCore>();
            // Scan once per handoff. Never claim human avatars, projectiles or unrelated scene views.
            foreach(var view in FindObjectsByType<RealtimeView>())
            {
                if(view.realtime != _realtime) continue;
                var hero  = view.GetComponent<CharacterCore>();
                var nexus = view.GetComponent<NexusController>();
                var tower = view.GetComponent<TowerController>();
                var unit  = view.GetComponent<MinionAICore>();
                var boss  = view.GetComponent<GuardianMech>();
                if(hero && (!hero.IsBot || hero.Sync.State.humanPlusOne > 0)) continue;
                if(!hero && !nexus && !tower && !unit && !boss) continue;
                if(!MatchAuthorityManager.Claim(_realtime, view))
                {
                    waiting = true;
                    continue;
                }
                if(hero)
                {
                    if(!hero.IsInitialized) waiting = true;
                    bots[hero.ParticipantId] = hero;
                }
                if(nexus)
                {
                    blueBase |= nexus.Team == Team.Blue;
                    redBase  |= nexus.Team == Team.Red;
                }
                if(boss) guardian = boss;
                if(_adopted.Contains(view)) continue;
                if(nexus) nexus.ResumeAuthority();
                if(tower) _actions.AdoptTower(tower);
                if(unit) _minions.Adopt(unit);
                _adopted.Add(view);
            }
            if(waiting) return;
            if(!blueBase || !redBase)
            {
                if(phase == MatchState.Syncing) SpawnMissingBases(blueBase, redBase);
                return;
            }
            if(phase != MatchState.Syncing)
                foreach(var entry in _lobbyManager.AllPlayers)
                    if(LobbyManager.IsBot(entry.Key) && !bots.ContainsKey((int)entry.Key))
                        return;
            if(!SpawnBots(bots)) return;
            if(phase == MatchState.InGame) FindAnyObjectByType<GuardianArena>()?.Adopt(guardian);
            _matchManager.State.simulationOwnerPlusOne = _realtime.clientID + 1;
            _managing                                  = true;
            _adopted.Clear();
            if(phase == MatchState.Syncing) _matchManager.ChangeState(MatchState.Warmup);
        }

        private bool SpawnBots(Dictionary<int, CharacterCore> existing)
        {
            var bluePlan = _bluePlan = new BotTeamPlan(Team.Blue, _routes, _minions);
            var redPlan  = _redPlan = new BotTeamPlan(Team.Red, _routes, _minions);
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
                    if(existing.TryGetValue((int)entry.Key, out var hero))
                    {
                        if(!hero.GetComponent<HeroBot>())
                        {
                            hero.RestorePerks(_economyManager.GetMatchXp(hero));
                            hero.ResumeBot();
                            hero.gameObject.AddComponent<HeroBot>().Initialize(hero, _routes, lane, _matchManager,
                                _economyManager, team == Team.Blue ? blueNexusSpawnPoint : redNexusSpawnPoint,
                                _actions, team == Team.Blue ? bluePlan : redPlan);
                        }
                        continue;
                    }
                    SpawnPlayer(entry.Value.classID, team, entry.Key, lane,
                        team == Team.Blue ? bluePlan : redPlan);
                }
                catch(Exception error)
                {
                    Debug.LogException(new InvalidOperationException(
                        $"Bot spawn failed for {entry.Value.playerName} ({team}, class {entry.Value.classID}).", error), this);
                    return false;
                }
            }
            return true;
        }

        private void SpawnMissingBases(bool blueExists, bool redExists)
        {
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient            = true,
                              destroyWhenOwnerLeaves   = false,
                              preventOwnershipTakeover = true,
                              useInstance              = _realtime
                          };

            if(!blueExists && blueNexusPrefab != null && blueNexusSpawnPoint != null)
            {
                var blueNexusObj = Realtime.Instantiate("Nexus/" + blueNexusPrefab.name, blueNexusSpawnPoint.position, blueNexusSpawnPoint.rotation, options);
                var blueNexus    = blueNexusObj.GetComponent<NexusController>();
                blueNexus?.InitializeNexus(Team.Blue);
            }

            if(!redExists && redNexusPrefab != null && redNexusSpawnPoint != null)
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
            if(_matchManager && _matchManager.State != null && _matchManager.State.seats.TryGetValue(clientId, out var frozen))
                return frozen.position;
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
