using System;
using System.Collections.Generic;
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
        // UI'ın dinleyeceği event
        public event Action OnLobbyUpdated;

        private Realtime _realtime;
        private uint     _localClientID;

        // Geçerli oyuncu listesini UI için dışarıya açıyoruz
        public IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> AllPlayers => model?.players;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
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

            // PlayerPrefs'ten ismi çek
            string savedName = PlayerPrefs.GetString("PlayerName", "Guest_" + UnityEngine.Random.Range(100, 999));

            // Odaya girer girmez kendini listeye ekle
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

                // Mevcut oyuncuların içindeki değişimleri de dinlemeliyiz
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

            var localPlayer = new LobbyPlayerModel
                              {
                                  playerName  = pName,
                                  teamID      = (int)assignedTeam,
                                  classID     = -1,
                                  loadoutData = "",
                                  isReady     = false
                              };

            model.players.Add(_localClientID, localPlayer);
        }

        // --- AĞ (NETWORK) EVENTLERİ ---

        private void OnPlayerAddedOrRemoved(RealtimeDictionary<LobbyPlayerModel> dictionary, uint key, LobbyPlayerModel playerModel, bool isRemote)
        {
            if(playerModel != null)
            {
                // Eklenen oyuncunun özellik değişimlerini (Örn: takım değiştirdi) dinle
                SubscribeToPlayer(playerModel);
            }
            NotifyLobbyUpdated();
        }

        private void SubscribeToPlayer(LobbyPlayerModel playerModel)
        {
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
                // Takım seçmediyse ready olamaz
                if((Team)localPlayer.teamID == Team.Neutral)
                {
                    Debug.LogWarning("Takım seçmeden hazır olamazsınız!");
                    return;
                }
                localPlayer.isReady = !localPlayer.isReady;
            }
        }

        // Odayı kuran kişi (Host) oyunu başlatmadan önce herkesin hazır olup olmadığını buradan kontrol eder
        public bool AreAllPlayersReady()
        {
            if(model == null || model.players.Count == 0) return false;

            // Projemizde ilk giren oyuncuyu (Host) ID 0 olarak kabul ediyoruz
            uint hostID = 0;

            foreach(var kvp in model.players)
            {
                // 1. KURAL: Host dahil HERKES takım ve sınıf seçmek zorundadır!
                if((Team)kvp.Value.teamID == Team.Neutral)
                    return false;
                if(kvp.Value.classID == -1)
                    return false;

                // 2. KURAL: Eğer bu oyuncu Host DEĞİLSE, isReady durumunu kontrol et.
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
