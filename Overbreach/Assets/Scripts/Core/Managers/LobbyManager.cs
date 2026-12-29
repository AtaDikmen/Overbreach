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
        internal void CycleBot(uint id, bool changeClass)
        {
            if(!_joined || _realtime.clientID != 0 || !IsBot(id) || model == null ||
               !model.players.TryGetValue(id, out var bot)) return;
            if(!changeClass)
            {
                bot.botDifficulty = (bot.botDifficulty + 1) % 3;
                return;
            }
            var classes = _contentRegistry.AllClasses;
            for(int step = 1; step <= classes.Length; step++)
            {
                int index = (bot.classID + step) % classes.Length;
                if(!classes[index] || !classes[index].Prefab) continue;
                bot.classID = index;
                break;
            }
        }

        public event Action OnLobbyUpdated;
        public event Action RoomFull;
        public event Action LeaderLeft;
        private bool        _joined;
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

        internal void SetBot(int seat, bool add)
        {
            if(!_joined || _realtime.clientID != 0 || model == null || seat < 0 || seat >= RoomCapacity) return;
            uint id = FirstBotId + (uint)seat;
            if(!add)
            {
                if(model.players.TryGetValue(id, out _)) model.players.Remove(id);
                return;
            }
            if(Seats(model.players)[seat].HasValue || model.players.Count >= RoomCapacity) return;
            string hero  = seat % TeamCapacity % 2 == 0 ? "class_warrior" : "class_archer";
            int    index = Array.FindIndex(_contentRegistry.AllClasses, c => c && c.ClassID == hero);
            if(index < 0) return;
            var bot = new LobbyPlayerModel
                      {
                          playerName    = $"Bot {seat + 1}",
                          teamID        = (int)(seat < TeamCapacity ? Team.Blue : Team.Red),
                          classID       = index,
                          loadoutData   = BotLoadout,
                          botDifficulty = 1,
                          isReady       = true
                      };
            model.players.Add(id, bot);
            bot.RequestOwnership();
            bot.destroyWhenOwnerLeaves = true;
        }

        private Realtime            _realtime;
        private UserDataManager     _userDataManager;
        private GameContentRegistry _contentRegistry;
        private uint                _localClientID;

        public IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> AllPlayers => model?.players;

        [Inject]
        public void Construct(Realtime realtime, UserDataManager userDataManager, GameContentRegistry contentRegistry)
        {
            _realtime        = realtime;
            _userDataManager = userDataManager;
            _contentRegistry = contentRegistry;
        }

        private void Start()
        {
            _realtime.didConnectToRoom += HandleConnectedToRoom;
        }

        private void OnDestroy()
        {
            if(_realtime != null)
                _realtime.didConnectToRoom -= HandleConnectedToRoom;
        }

        private void HandleConnectedToRoom(Realtime realtime)
        {
            _joined        = false;
            _localClientID = (uint)realtime.clientID;

            string savedName = PlayerPrefs.GetString("PlayerName", "Guest_" + UnityEngine.Random.Range(100, 999));
            AddLocalPlayerToRoster(savedName);
        }

        protected override void OnRealtimeModelReplaced(LobbyModel previousModel, LobbyModel currentModel)
        {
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

            int    defaultClassIndex = _contentRegistry?.AllClasses?.Length > 0 ? 0 : -1;
            string defaultLoadout    = GetActiveLoadoutDataString();

            var localPlayer = new LobbyPlayerModel
                              {
                                  playerName  = pName,
                                  teamID      = (int)assignedTeam,
                                  classID     = defaultClassIndex,
                                  loadoutData = defaultLoadout,
                                  isReady     = false
                              };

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
            if(_joined && key == 0 && _localClientID != 0) LeaderLeft?.Invoke();
            NotifyLobbyUpdated();
        }

        private void SubscribeToPlayer(LobbyPlayerModel player, bool subscribe = true)
        {
            if(player == null) return;
            if(subscribe)
            {
                player.teamIDDidChange        += Changed;
                player.classIDDidChange       += Changed;
                player.botDifficultyDidChange += Changed;
                player.loadoutDataDidChange   += Changed;
                player.isReadyDidChange       += Changed;
                player.playerNameDidChange    += Changed;
            }
            else
            {
                player.teamIDDidChange        -= Changed;
                player.classIDDidChange       -= Changed;
                player.botDifficultyDidChange -= Changed;
                player.loadoutDataDidChange   -= Changed;
                player.isReadyDidChange       -= Changed;
                player.playerNameDidChange    -= Changed;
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
                    local.teamID  = (int)seat;
                    local.isReady = false;
                    return;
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
            local.isReady = false;
            local.teamID  = (int)newTeam;
        }

        public void SetLocalClass(int classIndex)
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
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
                localPlayer.isReady = !localPlayer.isReady;
            }
        }

        public bool AreAllPlayersReady()
        {
            if(model?.players == null || model.players.Count == 0) return false;

            return CanStart(model.players);
        }

        internal static bool CanStart(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players)
        {
            int  blue = 0, red = 0;
            bool host = false;

            foreach(var kvp in players)
            {
                if(kvp.Value.teamID == (int)Team.Blue) blue++;
                else if(kvp.Value.teamID == (int)Team.Red) red++;
                else return false;
                if(kvp.Value.classID < 0 || blue > TeamCapacity || red > TeamCapacity) return false;
                if(kvp.Key == 0) host = true;
                else if(!kvp.Value.isReady) return false;
            }
            return host;
        }

        public bool UpdateLocalSelection(int classIndex, string loadoutData)
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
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
