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
        public event Action OnLobbyUpdated;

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
            _localClientID = (uint)realtime.clientID;

            string savedName = PlayerPrefs.GetString("PlayerName", "Guest_" + UnityEngine.Random.Range(100, 999));
            AddLocalPlayerToRoster(savedName);
        }

        protected override void OnRealtimeModelReplaced(LobbyModel previousModel, LobbyModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.players.modelAdded   -= OnPlayerAddedOrRemoved;
                previousModel.players.modelRemoved -= OnPlayerAddedOrRemoved;
            }

            if(currentModel != null)
            {
                currentModel.players.modelAdded   += OnPlayerAddedOrRemoved;
                currentModel.players.modelRemoved += OnPlayerAddedOrRemoved;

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

            var assignedTeam = (blueCount <= redCount) ? Team.Blue : Team.Red;

            int    defaultClassIndex = GetFirstUnlockedClassIndex();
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
        }

        // --- YARDIMCI VERİ METOTLARI ---

        private int GetFirstUnlockedClassIndex()
        {
            if(_contentRegistry?.AllClasses != null && _userDataManager?.IsDataLoaded == true)
            {
                for(int i = 0; i < _contentRegistry.AllClasses.Length; i++)
                {
                    if(_userDataManager.IsItemUnlocked(_contentRegistry.AllClasses[i].ClassID))
                    {
                        return i;
                    }
                }
            }
            return -1;
        }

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

        private void OnPlayerAddedOrRemoved(RealtimeDictionary<LobbyPlayerModel> dictionary, uint key, LobbyPlayerModel playerModel, bool isRemote)
        {
            if(playerModel != null)
            {
                SubscribeToPlayer(playerModel);
            }
            NotifyLobbyUpdated();
        }

        private void SubscribeToPlayer(LobbyPlayerModel playerModel)
        {
            if(playerModel == null) return;

            playerModel.teamIDDidChange      += (m, v) => NotifyLobbyUpdated();
            playerModel.classIDDidChange     += (m, v) => NotifyLobbyUpdated();
            playerModel.loadoutDataDidChange += (m, v) => NotifyLobbyUpdated();
            playerModel.isReadyDidChange     += (m, v) => NotifyLobbyUpdated();
            playerModel.playerNameDidChange  += (m, v) => NotifyLobbyUpdated();
        }

        private void NotifyLobbyUpdated()
        {
            OnLobbyUpdated?.Invoke();
        }

        // --- YEREL OYUNCU (LOCAL) KONTROLLERİ ---

        public void SetLocalTeam(Team newTeam)
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
                localPlayer.teamID = (int)newTeam;
            }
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

            uint hostID = 0;

            foreach(var kvp in model.players)
            {
                if((Team)kvp.Value.teamID == Team.Neutral)
                    return false;
                if(kvp.Value.classID == -1)
                    return false;

                if(kvp.Key != hostID && !kvp.Value.isReady)
                    return false;
            }

            return true;
        }

        public void UpdateLocalSelection(int classIndex, string loadoutData)
        {
            if(model != null && model.players.TryGetValue(_localClientID, out var localPlayer))
            {
                localPlayer.classID     = classIndex;
                localPlayer.loadoutData = loadoutData;
            }
        }
    }
}
