using System.Collections.Generic;
using Character;
using Core.Managers;
using Enums;
using Normal.Realtime;
using TowerSystem;
using UnityEngine;
using VContainer;

namespace Core.Systems
{
    public class GameplayActionManager : MonoBehaviour
    {
        [Header("Tower Prefabs")]
        [SerializeField] private List<GameObject> towerPrefabs; // Tüm kule prefabları burada olacak

        private EconomyManager _economyManager;
        private LobbyManager   _lobbyManager;
        private Realtime       _realtime;

        private bool IsHost => _realtime.clientID == 0;

        [Inject]
        public void Construct(EconomyManager economyManager, LobbyManager lobbyManager, Realtime realtime)
        {
            _economyManager = economyManager;
            _lobbyManager   = lobbyManager;
            _realtime       = realtime;
        }

        private void OnEnable()  => PlayerActionBroadcaster.OnGlobalActionRequested += HandleActionRequest;
        private void OnDisable() => PlayerActionBroadcaster.OnGlobalActionRequested -= HandleActionRequest;

        // BÜTÜN İŞLEMLER BURADA KONTROL EDİLİR
        private void HandleActionRequest(uint requesterID, GameActionType actionType, int socketID, int extraData)
        {
            if(!IsHost) return;

            Team playerTeam = GetPlayerTeam(requesterID);

            if(actionType == GameActionType.BuildTower)
            {
                int       towerCost     = 100; // Örnek fiyat, Data'dan çekilebilir.
                TowerType requestedType = (TowerType)extraData;

                // 1. Ekonomi Kontrolü
                if(_economyManager.TrySpendGoldHost(playerTeam, towerCost))
                {
                    // 2. Soketi Bul
                    TowerSocket targetSocket = FindSocketByID(socketID);
                    if(targetSocket != null)
                    {
                        // 3. Modeli Güncelle ve Kuleyi Spawnla
                        targetSocket.SetOccupiedByHost(playerTeam, requestedType);
                        SpawnTowerNetworked(targetSocket, playerTeam, requestedType);
                    }
                }
            }
        }

        private void SpawnTowerNetworked(TowerSocket socket, Team team, TowerType type)
        {
            int index = (int)type - 1;
            if(index < 0 || index >= towerPrefabs.Count) return;

            var towerPrefab = towerPrefabs[index];
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient            = true, // Host çağırıyor, yani sahibi Host olacak!
                              preventOwnershipTakeover = false,
                              destroyWhenOwnerLeaves   = false, // Kritik! Host düşse de kule kalır.
                              useInstance              = _realtime
                          };

            var towerObj = Realtime.Instantiate("Towers/" + towerPrefab.name, socket.towerAttachPoint.position, socket.towerAttachPoint.rotation, options);

            var netData                      = towerObj.GetComponent<TowerNetworkData>();
            if(netData != null) netData.Team = team;

            var controller = towerObj.GetComponent<TowerController>();
            if(controller != null)
            {
                controller.InitializeTower(team);
                controller.SetSocket(socket);
            }
        }

        private TowerSocket FindSocketByID(int id)
        {
            var sockets = FindObjectsByType<TowerSocket>(FindObjectsSortMode.None);
            foreach(var s in sockets)
                if(s.SocketID == id)
                    return s;
            return null;
        }

        private Team GetPlayerTeam(uint clientID)
        {
            foreach(var p in _lobbyManager.AllPlayers)
            {
                if(p.Key == clientID) return (Team)p.Value.teamID;
            }
            return Team.Neutral;
        }
    }
}
