using System.Collections.Generic;
using AI;
using Character;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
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
        private TowerDB        _towerDB;
        private WaveManager    _waveManager;

        private bool IsHost => _realtime.clientID == 0;

        private readonly Dictionary<(Team, MinionType), float> _specialSpawnCooldowns = new Dictionary<(Team, MinionType), float>();
        private const    float                                 SPECIAL_COOLDOWN_TIME  = 2.0f;

        [Inject]
        public void Construct(EconomyManager economyManager, LobbyManager lobbyManager, Realtime realtime, TowerDB towerDB, WaveManager waveManager)
        {
            _economyManager = economyManager;
            _lobbyManager   = lobbyManager;
            _realtime       = realtime;
            _towerDB        = towerDB;
            _waveManager    = waveManager;
        }

        private void OnEnable()  => PlayerActionBroadcaster.OnGlobalActionRequested += HandleActionRequest;
        private void OnDisable() => PlayerActionBroadcaster.OnGlobalActionRequested -= HandleActionRequest;

        // BÜTÜN İŞLEMLER BURADA KONTROL EDİLİR
        private void HandleActionRequest(uint requesterID, GameActionType actionType, int targetID, int extraData)
        {
            if(!IsHost) return;

            Team playerTeam = GetPlayerTeam(requesterID);

            switch(actionType)
            {
                case GameActionType.BuildTower:
                    HandleBuildTower(playerTeam, targetID, (TowerType)extraData);
                    break;
                case GameActionType.UpgradeTower:
                    HandleUpgradeTower(playerTeam, targetID);
                    break;
                case GameActionType.DestroyTower:
                    HandleDestroyTower(playerTeam, targetID);
                    break;
                case GameActionType.SpawnSpecialMinion:
                    HandleSpawnSpecialMinion(playerTeam, (MinionType)extraData);
                    break;
            }
        }

        private void HandleBuildTower(Team playerTeam, int socketID, TowerType requestedType)
        {
            var towerData = _towerDB.GetTowerData(requestedType);
            if(towerData == null) return;

            int towerCost = towerData.GetLevelData(1).Cost;

            if(_economyManager.TrySpendGoldHost(playerTeam, towerCost))
            {
                TowerSocket targetSocket = FindSocketByID(socketID);
                if(targetSocket != null)
                {
                    targetSocket.SetOccupiedByHost(playerTeam, requestedType);
                    SpawnTowerNetworked(targetSocket, playerTeam, requestedType);
                }
            }
        }

        private void HandleUpgradeTower(Team playerTeam, int socketID)
        {
            var towerNetData = FindTowerNetDataBySocketID(socketID);
            if(towerNetData == null) return;

            var towerData = _towerDB.GetTowerData(towerNetData.TowerType);
            if(towerNetData.Level >= towerData.MaxLevel) return; // Güvenlik kontrolü

            int upgradeCost = towerData.GetLevelData(towerNetData.Level + 1).Cost;

            if(_economyManager.TrySpendGoldHost(playerTeam, upgradeCost))
            {
                towerNetData.Level++; // Normcore otomatik senkronize edecek
            }
        }

        private void HandleDestroyTower(Team playerTeam, int socketID)
        {
            var towerNetData = FindTowerNetDataBySocketID(socketID);
            if(towerNetData == null) return;

            var controller = towerNetData.GetComponent<TowerController>();
            var healthCtrl = towerNetData.GetComponent<HealthController>();
            var towerData  = _towerDB.GetTowerData(towerNetData.TowerType);

            if(controller != null && healthCtrl != null && towerData != null)
            {
                // 1. Toplam yatırımı bul
                int totalInvested = towerData.GetTotalCost(towerNetData.Level);

                // 2. Can yüzdesini hesapla
                float healthPercentage = healthCtrl.CurrentHealth / healthCtrl.MaxHealth;

                // 3. İade miktarını hesapla (%50 * Can Yüzdesi)
                int refundAmount = Mathf.FloorToInt((totalInvested * 0.5f) * healthPercentage);

                // 4. Parayı takıma iade et
                _economyManager.TryRefundGoldHost(playerTeam, refundAmount);

                // 5. Kuleyi yık
                controller.DemolishTower();

                Debug.Log($"<color=cyan>[Refund]</color> {playerTeam} takımı kuleyi yıktı ve {refundAmount} Gold iade aldı. (Can: %{healthPercentage * 100})");
            }
        }

        private void HandleSpawnSpecialMinion(Team playerTeam, MinionType requestedType)
        {
            if(requestedType != MinionType.Golem && requestedType != MinionType.Healer) return;

            var cooldownKey = (playerTeam, requestedType);

            if(_specialSpawnCooldowns.TryGetValue(cooldownKey, out float lastSpawnTime))
            {
                if(Time.time - lastSpawnTime < SPECIAL_COOLDOWN_TIME)
                {
                    Debug.LogWarning($"[GameplayActionManager] {playerTeam} takımı için {requestedType} Cooldown beklemesinde!");
                    return;
                }
            }

            int cost = _waveManager.GetSpecialMinionCost(requestedType);

            if(_economyManager.TrySpendGoldHost(playerTeam, cost))
            {
                _specialSpawnCooldowns[cooldownKey] = Time.time;
                _waveManager.SpawnSpecialMinionHost(playerTeam, requestedType, LaneType.Mid);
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
                              destroyWhenOwnerLeaves   = false,
                              useInstance              = _realtime
                          };

            var towerObj = Realtime.Instantiate("Towers/" + towerPrefab.name, socket.towerAttachPoint.position, socket.towerAttachPoint.rotation, options);

            var netData = towerObj.GetComponent<TowerNetworkData>();
            if(netData != null)
            {
                netData.Team      = team;
                netData.SocketID  = socket.SocketID;
                netData.TowerType = type;
            }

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

        private TowerNetworkData FindTowerNetDataBySocketID(int socketID)
        {
            var towers = FindObjectsByType<TowerNetworkData>(FindObjectsSortMode.None);
            foreach(var t in towers)
                if(t.SocketID == socketID)
                    return t;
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
