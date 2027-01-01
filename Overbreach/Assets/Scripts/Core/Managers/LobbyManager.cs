using System;
using System.Collections.Generic;
using Core.Data;
using Enums;
using Models;
using Normal.Realtime;
using Normal.Realtime.Serialization;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    public class LobbyManager : RealtimeComponent<LobbyModel>
    {
        public const int TeamCapacity = 5;
        public const int RoomCapacity = TeamCapacity * 2;
        internal void CycleBotClass(uint id)
        {
            if(!_joined || !IsLeader || !IsBot(id) || model == null ||
               !model.players.TryGetValue(id, out var bot)) return;
            var classes = _contentRegistry.AllClasses;
            for(int step = 1; step <= classes.Length; step++)
            {
                int index = (bot.classID + step) % classes.Length;
                if(!classes[index] || !classes[index].Prefab ||
                   !Available(model.players, id, (Team)bot.teamID, index)) continue;
                bot.classID = index;
                break;
            }
        }

        public event Action                    OnLobbyUpdated;
        public event Action                    RoomFull;
        private readonly MatchAuthorityManager _authority = new();
        public           int                   LeaderId => _authority.Leader;
        public           bool                  IsLeader => MatchAuthorityManager.IsHost(_realtime);

        private MatchManager _match;
        private float        _noLeaderSince = -1f;
        public event Action  ElectionFailed;

        internal bool ReturnOnly { get; set; }
        internal bool HasOtherPlayer
        {
            get
            {
                if(model == null) return false;
                foreach(var pair in model.players)
                    if(pair.Key != _localClientID && !IsBot(pair.Key))
                        return true;
                return false;
            }
        }

        internal bool HasControl(int client) => client >= 0 && model != null &&
                                                model.players.TryGetValue((uint)client, out var player) && player.spawned;

        internal bool Returning        { get; private set; }
        internal uint LocalParticipant { get; private set; }
        internal bool ActiveMatch      => _match && _match.CurrentState is not (MatchState.Offline or MatchState.Lobby);

        internal bool Present(int client) => client >= 0 && model != null && model.players.TryGetValue((uint)client, out _);

        internal bool AllReadyForSimulation(bool requireSpawn)
        {
            if(!_joined || model == null) return false;
            foreach(var pair in model.players)
                if(!IsBot(pair.Key) && !(requireSpawn ? pair.Value.spawned : pair.Value.loaded))
                    return false;
            return true;
        }

        internal void MarkLoaded()
        {
            if(_joined && model != null && model.players.TryGetValue(_localClientID, out var local))
                local.loaded = true;
        }

        internal void BeginMatch()
        {
            if(!AreAllPlayersReady() || _match.CurrentState != MatchState.Lobby) return;
            var state     = _match.State;
            var positions = Seats(model.players);
            state.matchToken = Guid.NewGuid().ToString("N");
            foreach(var pair in model.players)
            {
                var p = pair.Value;
                state.seats.Add(pair.Key, new MatchSeat
                                          {
                                              key      = p.key ?? "", name         = p.playerName, team = p.teamID, hero = p.classID,
                                              loadout  = p.loadoutData, controller = (int)pair.Key,
                                              position = Array.IndexOf(positions, (uint?)pair.Key) % TeamCapacity
                                          });
            }
            _match.ChangeState(MatchState.Loading);
        }

        private bool TryReturn()
        {
            if(_match.CurrentState is not (MatchState.Warmup or MatchState.InGame) ||
               ReturnTicket.Room != _realtime.room.name || string.IsNullOrEmpty(ReturnTicket.PublicKey)) return false;
            foreach(var entry in _match.State.seats)
            {
                var seat = entry.Value;
                if(IsBot(entry.Key) || seat.key != ReturnTicket.PublicKey || Present(seat.controller)) continue;
                Returning        = true;
                LocalParticipant = entry.Key;
                var local = new LobbyPlayerModel
                            {
                                playerName  = seat.name, teamID     = seat.team, classID = seat.hero,
                                loadoutData = seat.loadout, isReady = true, participant  = (int)entry.Key,
                                proof       = ReturnTicket.Sign(_match.State.matchToken, _realtime.clientID)
                            };
                Join(local);
                return true;
            }
            return false;
        }

        private readonly HashSet<uint> _checkedReturns = new();
        private void AcceptReturns()
        {
            foreach(var pair in model.players)
            {
                var p = pair.Value;
                if(IsBot(pair.Key) || !p.loaded || string.IsNullOrEmpty(p.proof) || _checkedReturns.Contains(pair.Key)) continue;
                if(!_match.State.seats.TryGetValue((uint)p.participant, out var seat) ||
                   seat.controller == pair.Key || Present(seat.controller)) continue;
                _checkedReturns.Add(pair.Key);
                if(ReturnTicket.Verify(seat.key, _match.State.matchToken, (int)pair.Key, p.proof))
                    seat.controller = (int)pair.Key;
            }
        }

        internal void MarkSpawned()
        {
            if(_joined && model != null && model.players.TryGetValue(_localClientID, out var local))
            {
                local.spawned = true;
                Returning     = false;
            }
        }

        private void Update()
        {
            if(!_joined || !_realtime || !_realtime.connected || model == null)
            {
                _authority.Reset(_realtime);
                return;
            }
            var  state   = _match ? _match.CurrentState : MatchState.Offline;
            bool changed = _authority.Tick(_realtime, model, state is MatchState.Warmup or MatchState.InGame);
            if(LeaderId >= 0) _noLeaderSince           = -1f;
            else if(_noLeaderSince < 0) _noLeaderSince = Time.unscaledTime;
            else if(Time.unscaledTime - _noLeaderSince > MatchAuthorityManager.TimeoutSeconds)
            {
                _noLeaderSince = Time.unscaledTime;
                ElectionFailed?.Invoke();
            }
            if(IsLeader && state is (MatchState.Warmup or MatchState.InGame)) AcceptReturns();
            if(!changed) return;
            if(IsLeader)
                foreach(var pair in model.players)
                    if(IsBot(pair.Key))
                        pair.Value.RequestOwnership();
            OnLobbyUpdated?.Invoke();
        }

        private bool _joined, _movingTeam;
        // Normcore dictionary keys are 28-bit. Reserve ten high keys away from client IDs.
        internal const uint   FirstBotId = 250_000_000;
        internal const string BotLoadout = "twr_scorch,twr_tesla,twr_cryo,unit_golem,unit_healerdrone,unit_commander";

        internal static bool IsBot(uint id) => id >= FirstBotId && id < FirstBotId + RoomCapacity;

        // Bots keep the clicked seat. Humans take the remaining seats in client ID order.
        internal static uint?[] Seats(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players)
        {
            var seats = new uint?[RoomCapacity];
            if(players == null) return seats;
            var humans = new List<KeyValuePair<uint, LobbyPlayerModel>>();
            foreach(var pair in players)
            {
                if(IsBot(pair.Key)) seats[pair.Key - FirstBotId] = pair.Key;
                else humans.Add(pair);
            }
            humans.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach(var pair in humans)
            {
                int start = pair.Value.teamID == (int)Team.Blue ? 0 : TeamCapacity;
                if(pair.Value.teamID == (int)Team.Neutral) continue;
                for(int i = start; i < start + TeamCapacity; i++)
                    if(!seats[i].HasValue)
                    {
                        seats[i] = pair.Key;
                        break;
                    }
            }
            return seats;
        }

        internal static bool BotsOnly(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players, Team team)
        {
            bool found = false;
            foreach(var pair in players)
            {
                if(pair.Value.teamID != (int)team) continue;
                if(!IsBot(pair.Key)) return false;
                found = true;
            }
            return found;
        }

        // In a simultaneous pick, fixed bot seats and then lower client IDs have priority.
        // Each peer repairs only its own selection.
        internal static bool Available(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players, uint self,
            Team                                                                         team,    int  index, bool earlierOnly = false)
        {
            if(index < 0) return false;
            foreach(var pair in players)
            {
                if(pair.Key == self || pair.Value.teamID != (int)team || pair.Value.classID != index) continue;
                if(!earlierOnly || IsBot(pair.Key) || pair.Key < self) return false;
            }
            return true;
        }

        private bool Playable(int index) => _contentRegistry && index >= 0 &&
                                            index < _contentRegistry.AllClasses.Length && _contentRegistry.AllClasses[index] &&
                                            _contentRegistry.AllClasses[index].Prefab;

        internal bool CanPick(int index) => Playable(index) &&
                                            (model == null || !model.players.TryGetValue(_localClientID, out var local) ||
                                             Available(model.players, _localClientID, (Team)local.teamID, index));

        private int FreeClass(Team team)
        {
            var classes = _contentRegistry?.AllClasses;
            for(int i = 0; classes != null && i < classes.Length; i++)
                if(Playable(i) && Available(model.players, _localClientID, team, i))
                    return i;
            return -1;
        }

        // Prefer an unfilled role without changing existing picks.
        private int BotClass(Team team)
        {
            var classes = _contentRegistry.AllClasses;
            if(classes == null || classes.Length == 0) return -1;
            int start = UnityEngine.Random.Range(0, classes.Length);
            int best  = -1, bestScore = int.MaxValue;
            for(int offset = 0; offset < classes.Length; ++offset)
            {
                int index     = (start + offset) % classes.Length;
                var candidate = classes[index];
                if(!candidate || !candidate.Prefab || !Available(model.players, uint.MaxValue, team, index)) continue;
                var role      = AI.BotProfile.RoleOf(candidate.ClassID);
                int sameClass = 0, sameRole = 0;
                foreach(var pair in model.players)
                {
                    if(pair.Value.teamID != (int)team) continue;
                    int other = pair.Value.classID;
                    if(other < 0 || other >= classes.Length || !classes[other]) continue;
                    if(other == index) sameClass++;
                    if(AI.BotProfile.RoleOf(classes[other].ClassID) == role) sameRole++;
                }
                int score = AI.BotProfile.DraftScore(role, sameClass, sameRole);
                if(score >= bestScore) continue;
                bestScore = score;
                best      = index;
            }
            return best;
        }

        internal void SetBot(int seat, bool add)
        {
            if(!_joined || !IsLeader || model == null || seat < 0 || seat >= RoomCapacity) return;
            uint id = FirstBotId + (uint)seat;
            if(!add)
            {
                if(model.players.TryGetValue(id, out _)) model.players.Remove(id);
                return;
            }
            if(Seats(model.players)[seat].HasValue || model.players.Count >= RoomCapacity) return;
            Team team  = seat < TeamCapacity ? Team.Blue : Team.Red;
            int  index = BotClass(team);
            if(index < 0) return;
            var bot = new LobbyPlayerModel
                      {
                          playerName  = $"Bot {seat + 1}",
                          teamID      = (int)team,
                          classID     = index,
                          loadoutData = BotLoadout,
                          isReady     = true
                      };
            model.players.Add(id, bot);
            bot.RequestOwnership();
            bot.destroyWhenOwnerLeaves = false;
        }

        private Realtime            _realtime;
        private UserDataManager     _userDataManager;
        private GameContentRegistry _contentRegistry;
        private uint                _localClientID;

        public IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> AllPlayers => model?.players;

        [Inject]
        public void Construct(Realtime realtime, UserDataManager userDataManager, GameContentRegistry contentRegistry, MatchManager match)
        {
            _realtime        = realtime;
            _userDataManager = userDataManager;
            _contentRegistry = contentRegistry;
            _match           = match;
        }

        private void Start()
        {
            _realtime.didConnectToRoom += HandleConnectedToRoom;
        }

        private void OnDestroy()
        {
            _authority.Reset(_realtime);
            if(_realtime != null)
                _realtime.didConnectToRoom -= HandleConnectedToRoom;
        }

        private void HandleConnectedToRoom(Realtime realtime)
        {
            _joined        = false;
            _localClientID = (uint)realtime.clientID;
            _noLeaderSince = -1f;
            _checkedReturns.Clear();
            LocalParticipant = _localClientID;
            Returning        = false;
            bool resumeOnly = ReturnOnly;
            ReturnOnly = false;
            if(resumeOnly && (!ActiveMatch || _match.CurrentState == MatchState.EndGame ||
                              _match.State.matchToken != ReturnTicket.MatchToken))
            {
                ReturnTicket.Clear();
                return;
            }
            if(ActiveMatch)
            {
                if(TryReturn()) _match.ResumeScene();
                return;
            }
            if(realtime.room.offlineMode) ReturnTicket.Clear();
            else ReturnTicket.Begin(realtime.room.name);

            string savedName = PlayerPrefs.GetString("PlayerName", "Guest_" + UnityEngine.Random.Range(100, 999));
            AddLocalPlayerToRoster(savedName);
        }

        protected override void OnRealtimeModelReplaced(LobbyModel previousModel, LobbyModel currentModel)
        {
            _authority.Reset(_realtime);
            _joined = false;
            if(previousModel != null)
            {
                previousModel.players.modelAdded   -= OnPlayerAdded;
                previousModel.players.modelRemoved -= OnPlayerRemoved;
                foreach(var item in previousModel.players) SubscribeToPlayer(item.Value, false);
            }

            if(currentModel != null)
            {
                currentModel.players.modelAdded   += OnPlayerAdded;
                currentModel.players.modelRemoved += OnPlayerRemoved;

                foreach(var kvp in currentModel.players)
                {
                    SubscribeToPlayer(kvp.Value);
                }

                NotifyLobbyUpdated();
            }
        }

        private void AddLocalPlayerToRoster(string pName)
        {
            if(model == null) return;

            int blueCount = 0;
            int redCount  = 0;

            foreach(var kvp in model.players)
            {
                if(kvp.Value.teamID == (int)Team.Blue) blueCount++;
                else if(kvp.Value.teamID == (int)Team.Red) redCount++;
            }

            if(model.players.Count >= RoomCapacity)
            {
                RoomFull?.Invoke();
                return;
            }
            var assignedTeam = blueCount <= redCount ? Team.Blue : Team.Red;

            int    defaultClassIndex = FreeClass(assignedTeam);
            string defaultLoadout    = GetActiveLoadoutDataString();

            var localPlayer = new LobbyPlayerModel
                              {
                                  key         = ReturnTicket.PublicKey ?? "",
                                  participant = (int)_localClientID,
                                  playerName  = pName,
                                  teamID      = (int)assignedTeam,
                                  classID     = defaultClassIndex,
                                  loadoutData = defaultLoadout,
                                  isReady     = false
                              };

            Join(localPlayer);
        }

        private void Join(LobbyPlayerModel localPlayer)
        {
            model.players.Add(_localClientID, localPlayer);
            localPlayer.RequestOwnership();
            localPlayer.destroyWhenOwnerLeaves = true;
            _joined                            = true;
            NotifyLobbyUpdated();
        }

        // --- YARDIMCI VERİ METOTLARI ---


        private string GetActiveLoadoutDataString()
        {
            if(_userDataManager?.IsDataLoaded == true)
            {
                var loadoutData = _userDataManager.LoadoutData;
                if(loadoutData?.Decks != null && loadoutData.Decks.Count > loadoutData.ActiveDeckIndex)
                {
                    var deck = loadoutData.Decks[loadoutData.ActiveDeckIndex];

                    // List allocation optimize edildi
                    var allItems = new List<string>(deck.SelectedTowers.Count + deck.SelectedUnits.Count);
                    allItems.AddRange(deck.SelectedTowers);
                    allItems.AddRange(deck.SelectedUnits);

                    return string.Join(",", allItems);
                }
            }
            return "";
        }

        // --- AĞ (NETWORK) EVENTLERİ ---

        private void OnPlayerAdded(RealtimeDictionary<LobbyPlayerModel> dictionary, uint key, LobbyPlayerModel playerModel, bool isRemote)
        {
            if(playerModel != null)
            {
                SubscribeToPlayer(playerModel);
            }
            NotifyLobbyUpdated();
        }

        private void OnPlayerRemoved(RealtimeDictionary<LobbyPlayerModel> dictionary, uint key, LobbyPlayerModel player, bool remote)
        {
            SubscribeToPlayer(player, false);
            NotifyLobbyUpdated();
        }

        private void SubscribeToPlayer(LobbyPlayerModel player, bool subscribe = true)
        {
            if(player == null) return;
            if(subscribe)
            {
                player.teamIDDidChange      += Changed;
                player.classIDDidChange     += Changed;
                player.loadoutDataDidChange += Changed;
                player.isReadyDidChange     += Changed;
                player.playerNameDidChange  += Changed;
            }
            else
            {
                player.teamIDDidChange      -= Changed;
                player.classIDDidChange     -= Changed;
                player.loadoutDataDidChange -= Changed;
                player.isReadyDidChange     -= Changed;
                player.playerNameDidChange  -= Changed;
            }
        }

        private void Changed<T>(LobbyPlayerModel player, T value) => NotifyLobbyUpdated();

        // Concurrent joins can see the same last seat. Resolve in client ID order on
        // every peer, with each client moving only its own player.
        internal static Team ResolveSeat(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players, uint id, Team preferred)
        {
            int earlier = 0, ahead = 0;
            foreach(var pair in players)
            {
                if(!IsBot(pair.Key) && pair.Key >= id) continue;
                earlier++;
                if(pair.Value.teamID == (int)preferred) ahead++;
            }
            if(earlier >= RoomCapacity) return Team.Neutral;
            if(ahead < TeamCapacity) return preferred;
            return preferred == Team.Blue ? Team.Red : Team.Blue;
        }

        private void NotifyLobbyUpdated()
        {
            if(_movingTeam || ActiveMatch) return;
            if(_joined && model != null && model.players.TryGetValue(_localClientID, out var local))
            {
                var seat = ResolveSeat(model.players, _localClientID, (Team)local.teamID);
                if(seat == Team.Neutral)
                {
                    _joined = false;
                    model.players.Remove(_localClientID);
                    RoomFull?.Invoke();
                    return;
                }
                if(seat != (Team)local.teamID)
                {
                    MoveTeam(local, seat);
                    return;
                }
                if(!Playable(local.classID) || !Available(model.players, _localClientID, seat, local.classID, true))
                {
                    int next = FreeClass(seat);
                    if(next != local.classID)
                    {
                        local.classID = next;
                        local.isReady = false;
                        return;
                    }
                }
            }
            OnLobbyUpdated?.Invoke();
        }

        public void SetLocalTeam(Team newTeam)
        {
            if(newTeam != Team.Blue && newTeam != Team.Red) return;
            if(model == null || !model.players.TryGetValue(_localClientID, out var local) || local.teamID == (int)newTeam) return;
            int count = 0;
            foreach(var pair in model.players)
                if(pair.Value.teamID == (int)newTeam && ++count >= TeamCapacity)
                    return;
            MoveTeam(local, newTeam);
        }

        private void MoveTeam(LobbyPlayerModel local, Team team)
        {
            int pick = Available(model.players, _localClientID, team, local.classID) ? local.classID : FreeClass(team);
            _movingTeam = true;
            try
            {
                local.isReady = false;
                local.teamID  = (int)team;
                local.classID = pick;
            }
            finally
            {
                _movingTeam = false;
            }
            NotifyLobbyUpdated();
        }

        public void SetLocalClass(int classIndex)
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
                if(!CanPick(classIndex) || localPlayer.classID == classIndex) return;
                localPlayer.isReady = false;
                localPlayer.classID = classIndex;
            }
        }

        public void ToggleLocalReady()
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
                if((Team)localPlayer.teamID == Team.Neutral)
                {
                    Debug.LogWarning("Takım seçmeden hazır olamazsınız!");
                    return;
                }
                if(!localPlayer.isReady && !CanPick(localPlayer.classID)) return;
                localPlayer.isReady = !localPlayer.isReady;
            }
        }

        public bool AreAllPlayersReady()
        {
            if(model?.players == null || model.players.Count == 0) return false;

            foreach(var pair in model.players)
                if(!Playable(pair.Value.classID))
                    return false;
            return IsLeader && CanStart(model.players, LeaderId);
        }

        internal static bool CanStart(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players, int leader)
        {
            int  blue  = 0, red = 0;
            bool host  = false;
            var  picks = new HashSet<(int team, int hero)>();

            foreach(var kvp in players)
            {
                if(kvp.Value.teamID == (int)Team.Blue) blue++;
                else if(kvp.Value.teamID == (int)Team.Red) red++;
                else return false;
                if(kvp.Value.classID < 0 || blue > TeamCapacity || red > TeamCapacity) return false;
                if(!picks.Add((kvp.Value.teamID, kvp.Value.classID))) return false;
                if(kvp.Key == leader && !IsBot(kvp.Key)) host = true;
                else if(!kvp.Value.isReady) return false;
            }
            return host;
        }

        public bool UpdateLocalSelection(int classIndex, string loadoutData)
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
                if(!CanPick(classIndex)) return false;
                if(localPlayer.classID != classIndex || localPlayer.loadoutData != loadoutData)
                    localPlayer.isReady = false;
                localPlayer.classID     = classIndex;
                localPlayer.loadoutData = loadoutData;
                return true;
            }
            return false;
        }
    }
}
