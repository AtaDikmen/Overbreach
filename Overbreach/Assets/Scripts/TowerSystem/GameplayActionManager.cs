using System.Collections.Generic;
using AI;
using Character;
using Core.Data;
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
        private readonly Dictionary<int, TowerSocket> _sockets = new();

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

        private readonly HashSet<Team>                                                         _firstTower = new();
        private readonly Dictionary<Team, (CharacterCore hero, TowerSocket site, float until)> _builders   = new();

        internal bool TryOpeningTower(CharacterCore hero, Vector3 centre, out Vector3 goal)
        {
            goal = default;
            Team team = hero.PlayerTeam;
            if(!IsHost || !_economyManager.IsPlaying || !hero.IsBot || _firstTower.Contains(team) ||
               _lobbyManager.AllPlayers == null || hero.HealthController.IsDead) return false;
            var data = _towerDB.GetTowerData(TowerType.Scorch);
            if(!data || !data.CanBuildLevel(1)) return false;
            int cost = data.GetLevelData(1).Cost;
            int gold = _economyManager.GetTeamGold(team);
            if(gold < cost || (cost > gold / 5 && !LobbyManager.BotsOnly(_lobbyManager.AllPlayers, team)))
                return false;

            if(!_builders.TryGetValue(team, out var order) || !order.hero || order.hero.HealthController.IsDead ||
               !order.site || !order.site.CanInteract(team) || order.until < Time.time)
            {
                TowerSocket site = null;
                float       best = 45f * 45f;
                foreach(var socket in _sockets.Values)
                {
                    if(!socket || !socket.isActiveAndEnabled || !socket.AllowsGate(team) || !socket.CanInteract(team)) continue;
                    float d = (socket.transform.position - centre).sqrMagnitude;
                    if(d >= best || (socket.transform.position - hero.transform.position).sqrMagnitude > 22f * 22f) continue;
                    best = d;
                    site = socket;
                }
                if(!site) return false;
                order           = (hero, site, Time.time + 5f);
                _builders[team] = order;
            }
            if(order.hero != hero) return false;
            goal = order.site.transform.position;
            if(!WithinBuildRange(hero, order.site)) return true;

            HandleBuildTower(team, order.site.SocketID, TowerType.Scorch, LobbyManager.BotLoadout);
            _builders.Remove(team);
            return false;
        }

        private static bool WithinBuildRange(CharacterCore hero, TowerSocket socket)
        {
            if(!hero.Interaction) return false;
            float range = hero.Interaction.Range;
            return (hero.transform.position - socket.transform.position).sqrMagnitude <= range * range;
        }

        private float _nextBotOrder;
        private int   _orders, _waves;

        private void Update()
        {
            if(!_realtime || !IsHost || !_economyManager.IsPlaying || Time.time < _nextBotOrder) return;
            _nextBotOrder = Time.time + 10f;
            var roster = _lobbyManager.AllPlayers;
            if(roster == null) return;
            // Only all-bot teams can keep spending after the opening tower.
            if(LobbyManager.BotsOnly(roster, Team.Blue)) OrderForBots(Team.Blue);
            if(LobbyManager.BotsOnly(roster, Team.Red)) OrderForBots(Team.Red);
        }

        private void OrderForBots(Team team)
        {
            bool alive = false;
            foreach(var hero in PlayerRegistry.Players)
            {
                if(!hero || !hero.IsBot || hero.PlayerTeam != team || hero.HealthController.IsDead) continue;
                alive = true;
                break;
            }
            if(!alive || (!_firstTower.Contains(team) && _economyManager.MatchSeconds < 48f)) return;
            int         gold    = _economyManager.GetTeamGold(team);
            TowerSocket site    = null;
            float       nearest = float.MaxValue;
            int         built   = 0;
            foreach(var socket in _sockets.Values)
            {
                if(!socket || !socket.isActiveAndEnabled) continue;
                if(socket.Occupant == team) built++;
                if(!socket.AllowsGate(team) || !socket.CanInteract(team)) continue;
                foreach(var hero in PlayerRegistry.Players)
                {
                    if(!hero || !hero.IsBot || hero.PlayerTeam != team || hero.HealthController.IsDead ||
                       !WithinBuildRange(hero, socket)) continue;
                    float distance = (hero.transform.position - socket.transform.position).sqrMagnitude;
                    if(distance >= nearest) continue;
                    nearest = distance;
                    site    = socket;
                }
            }

            if(site && (built < 2 || _orders % 3 == 0))
            {
                var type = built % 2 == 0 ? TowerType.Scorch : TowerType.Tesla;
                var data = _towerDB.GetTowerData(type);
                if(!data || !data.CanBuildLevel(1) || gold < data.GetLevelData(1).Cost) return;
                HandleBuildTower(team, site.SocketID, type, LobbyManager.BotLoadout);
            }
            else
            {
                if(_orders % 3 == 1 && built > 0)
                {
                    foreach(var tower in FindObjectsByType<TowerController>())
                    {
                        if(!tower.CanManage(team) || !tower.TryGetComponent<TowerSync>(out var sync) ||
                           sync.Level >= tower.Data.MaxLevel || !tower.TryGetComponent<HealthController>(out var hp)) continue;
                        if(gold < tower.Data.GetLevelData(sync.Level + 1).Cost) return;
                        HandleUpgradeTower(team, hp.EntityID, sync.Level);
                        break;
                    }
                }
                if(_economyManager.GetTeamGold(team) == gold)
                {
                    var lane = (_waves % 3) switch { 0 => LaneType.Mid, 1 => LaneType.Top, _ => LaneType.Bottom };
                    HandleSpawnSpecialMinion(team, MinionType.Golem, lane, true, LobbyManager.BotLoadout);
                    if(_economyManager.GetTeamGold(team) < gold) _waves++;
                }
            }
            if(_economyManager.GetTeamGold(team) < gold) _orders++;
        }

        // BÜTÜN İŞLEMLER BURADA KONTROL EDİLİR
        private void HandleActionRequest(uint requesterID, GameActionType actionType, int targetID, int extraData)
        {
            if(!IsHost) return;

            if(_lobbyManager.AllPlayers == null) return;
            Team playerTeam = GetPlayerTeam(requesterID, out string loadout);
            if(playerTeam != Team.Blue && playerTeam != Team.Red) return;

            switch(actionType)
            {
                case GameActionType.BuildTower:
                    HandleBuildTower(playerTeam, targetID, (TowerType)extraData, loadout);
                    break;
                case GameActionType.UpgradeTower:
                    HandleUpgradeTower(playerTeam, targetID, extraData);
                    break;
                case GameActionType.DestroyTower:
                    HandleDestroyTower(playerTeam, targetID, extraData);
                    break;
                case GameActionType.SpawnSpecialMinion:
                case GameActionType.QueueSpecialMinion:
                    HandleSpawnSpecialMinion(playerTeam, (MinionType)extraData, (LaneType)targetID,
                        actionType == GameActionType.QueueSpecialMinion, loadout);
                    break;
            }
        }

        private void HandleBuildTower(Team team, int socketID, TowerType type, string loadout)
        {
            var data = _towerDB.GetTowerData(type);
            if(data == null || !data.CanBuildLevel(1) || string.IsNullOrEmpty(loadout) ||
               System.Array.IndexOf(loadout.Split(','), data.TowerID) < 0) return;

            var level  = data.GetLevelData(1);
            var prefab = data.TowerPrefab;
            if(!_sockets.TryGetValue(socketID, out var socket) || socket == null ||
               !socket.isActiveAndEnabled || socket.towerAttachPoint == null || !socket.CanInteract(team) ||
               !prefab.TryGetComponent<TowerController>(out var template) || template.Data != data ||
               !prefab.TryGetComponent<TowerSync>(out _)) return;

            if(!_economyManager.TrySpendGoldHost(team, level.Cost)) return;
            GameObject tower     = null;
            bool       committed = false;
            try
            {
                var point = socket.towerAttachPoint;
                tower = Realtime.Instantiate("Towers/" + prefab.name, point.position, point.rotation,
                    new Realtime.InstantiateOptions
                    {
                        ownedByClient            = true,
                        preventOwnershipTakeover = true,
                        destroyWhenOwnerLeaves   = false,
                        useInstance              = _realtime
                    });

                if(tower == null || !tower.TryGetComponent<TowerSync>(out var sync) ||
                   !tower.TryGetComponent<TowerController>(out var controller) || controller.Data != data) return;

                controller.SetSocket(socket);
                sync.SocketID  = socketID;
                sync.TowerType = type;
                sync.Team      = team; // TowerSync initializes stats and health on team change.
                var health = tower.GetComponent<HealthController>();
                if(health == null || health.EntityID == 0 || health.CurrentHealth <= 0) return;
                committed = socket.TryOccupyByHost(team, type);
                if(committed) _firstTower.Add(team);
            }
            finally
            {
                if(!committed)
                {
                    _economyManager.TryAddGoldHost(team, level.Cost);
                    if(tower != null) Realtime.Destroy(tower);
                    Debug.LogWarning($"Kule kurulamadı, altın iade edildi. Socket: {socketID}");
                }
            }
        }

        private static bool TryGetManagedTower(Team team,       int           entityID, int expectedLevel,
            out TowerController                     controller, out TowerSync sync)
        {
            var target = EntityRegistry.GetTransform(entityID);
            controller = target != null ? target.GetComponent<TowerController>() : null;
            sync       = controller != null ? controller.GetComponent<TowerSync>() : null;
            return sync != null && sync.Team == team && sync.Level == expectedLevel && expectedLevel > 0 &&
                   controller.Data != null && controller.Data.TowerType == sync.TowerType && controller.CanManage(team);
        }

        private void HandleUpgradeTower(Team team, int entityID, int expectedLevel)
        {
            if(!TryGetManagedTower(team, entityID, expectedLevel, out var tower, out var sync) ||
               expectedLevel >= tower.Data.MaxLevel) return;

            var next = tower.Data.GetLevelData(expectedLevel + 1);
            if(tower.Data.CanBuildLevel(expectedLevel + 1) &&
               _economyManager.TrySpendGoldHost(team, next.Cost))
                sync.Level = expectedLevel + 1;
        }

        private void HandleDestroyTower(Team team, int entityID, int expectedLevel)
        {
            if(!TryGetManagedTower(team, entityID, expectedLevel, out var tower, out _)) return;
            var health = tower.GetComponent<HealthController>();
            if(health.MaxHealth <= 0) return;

            int refund = tower.Data.GetRefund(expectedLevel, health.CurrentHealth, health.MaxHealth);
            if(tower.TryDemolishTower(team))
                _economyManager.TryAddGoldHost(team, refund);
        }

        private void HandleSpawnSpecialMinion(Team playerTeam, MinionType requestedType, LaneType lane, bool nextWave, string loadout)
        {
            if(!_economyManager.IsPlaying || lane is not (LaneType.Top or LaneType.Mid or LaneType.Bottom)) return;
            var cooldownKey = (playerTeam, requestedType);

            if(_specialSpawnCooldowns.TryGetValue(cooldownKey, out float lastSpawnTime))
            {
                if(Time.time - lastSpawnTime < SPECIAL_COOLDOWN_TIME)
                {
                    Debug.LogWarning($"[GameplayActionManager] {playerTeam} takımı için {requestedType} Cooldown beklemesinde!");
                    return;
                }
            }

            int cost = _waveManager.GetSpecialMinionCost(requestedType, loadout);

            if(cost <= 0 || !_economyManager.TrySpendGoldHost(playerTeam, cost)) return;

            bool accepted = false;
            try
            {
                accepted = _waveManager.TrySpawnSpecialMinionHost(playerTeam, requestedType, lane, nextWave);
            }
            finally
            {
                if(!accepted) _economyManager.TryAddGoldHost(playerTeam, cost);
            }

            if(!accepted) return;
            _specialSpawnCooldowns[cooldownKey] = Time.time;
            if(!nextWave) _waveManager.NotifySpecialSpawn(playerTeam, requestedType);
        }

        public void RegisterSocket(TowerSocket socket)
        {
            if(_sockets.TryGetValue(socket.SocketID, out var existing) && existing != null && existing != socket)
            {
                Debug.LogError($"Tekrarlanan kule soketi: {socket.SocketID}", socket);
                return;
            }
            _sockets[socket.SocketID] = socket;
        }

        public void UnregisterSocket(TowerSocket socket)
        {
            if(_sockets.TryGetValue(socket.SocketID, out var current) && current == socket)
                _sockets.Remove(socket.SocketID);
        }

        private Team GetPlayerTeam(uint clientID, out string loadout)
        {
            loadout = null;
            foreach(var p in _lobbyManager.AllPlayers)
            {
                if(p.Key != clientID) continue;
                loadout = p.Value.loadoutData;
                return (Team)p.Value.teamID;
            }
            return Team.Neutral;
        }
    }
}
