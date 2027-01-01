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

        private bool IsHost => _economyManager && _economyManager.CanProcessOrders;

        [Inject] private MatchManager _match;
        private const    float        SPECIAL_COOLDOWN_TIME = 2.0f;

        [Inject]
        public void Construct(EconomyManager economyManager, LobbyManager lobbyManager, Realtime realtime, TowerDB towerDB, WaveManager waveManager)
        {
            _economyManager = economyManager;
            _lobbyManager   = lobbyManager;
            _realtime       = realtime;
            _towerDB        = towerDB;
            _waveManager    = waveManager;
        }

        internal bool Ready => IsHost;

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
            if(!BotEconomy.OpeningAllowed(gold, cost, LobbyManager.BotsOnly(_lobbyManager.AllPlayers, team)))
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

        private                 float                        _nextBotOrder;
        private readonly        Dictionary<Team, BotEconomy> _budgets = new();
        private static readonly MinionType[]                 BotUnits = { MinionType.Golem, MinionType.Healer, MinionType.Commander };

        internal void RegisterBotPlan(Team team, BotTeamPlan plan) => _budgets[team] = new BotEconomy(plan);

        private void Update()
        {
            if(!_realtime || !IsHost || !_economyManager.IsPlaying || Time.time < _nextBotOrder) return;
            _nextBotOrder = Time.time + 2f;
            var roster = _lobbyManager.AllPlayers;
            if(roster == null) return;
            foreach(var pair in _budgets)
            {
                if(!LobbyManager.BotsOnly(roster, pair.Key))
                {
                    pair.Value.Pending = default;
                    continue;
                }
                OrderForBots(pair.Key, pair.Value);
            }
        }

        private void OrderForBots(Team team, BotEconomy budget)
        {
            float now = Time.time;
            if(now < budget.NextPurchase || _economyManager.MatchSeconds < 48f) return;
            if(budget.Pending.Builder)
            {
                if(!budget.Pending.Builder.HealthController.IsDead && now < budget.Deadline) return;
                budget.CancelConstruction(now);
            }
            bool alive = false;
            foreach(var hero in PlayerRegistry.Players)
                if(hero && hero.IsInitialized && hero.IsBot && hero.PlayerTeam == team && !hero.HealthController.IsDead)
                {
                    alive = true;
                    break;
                }
            if(!alive) return;

            int gold  = _economyManager.GetTeamGold(team);
            var basic = _towerDB.GetTowerData(TowerType.Scorch);
            if(!basic || !basic.CanBuildLevel(1)) return;
            int reserve = basic.GetLevelData(1).Cost;
            if(gold < reserve) return;
            budget.Scan(team);
            BotEconomy.Order best = default;
            foreach(var socket in _sockets.Values)
            {
                if(!socket || !socket.isActiveAndEnabled || !socket.AllowsGate(team) || !socket.CanInteract(team)) continue;
                budget.ConsiderTower(ref best, _towerDB, socket, null, gold, reserve);
            }
            foreach(var tower in TowerController.Active)
                if(tower && tower.Operational && tower.OwnerTeam == team && tower.CanManage(team))
                    budget.ConsiderTower(ref best, _towerDB, null, tower, gold, reserve);

            if(!_waveManager.HasQueuedSpecial(team))
                foreach(var type in BotUnits)
                {
                    int cost = _waveManager.GetSpecialMinionCost(type, LobbyManager.BotLoadout);
                    budget.ConsiderUnit(ref best, type, cost, gold, reserve, now);
                }
            if(best.Score <= 0) return;
            if(best.Builder)
            {
                budget.Pending  = best;
                budget.Deadline = now + 7f;
                return;
            }
            HandleSpawnSpecialMinion(team, best.Unit, best.Lane, true, LobbyManager.BotLoadout);
            if(_economyManager.GetTeamGold(team) < gold) budget.Record(best.Lane, now);
        }

        internal bool TryBotConstruction(CharacterCore hero, out Vector3 goal)
        {
            goal = default;
            Team team = hero.PlayerTeam;
            if(!IsHost || !_economyManager.IsPlaying || !hero.IsBot || !_budgets.TryGetValue(team, out var budget) ||
               budget.Pending.Builder != hero) return false;
            var order  = budget.Pending;
            var roster = _lobbyManager.AllPlayers;
            int gold   = _economyManager.GetTeamGold(team);
            if(roster == null || !LobbyManager.BotsOnly(roster, team) || Time.time >= budget.Deadline ||
               !hero.Interaction || hero.HealthController.IsDead || gold < order.Cost ||
               !BotTactics.SafeAbility(hero, order.Goal) ||
               (order.Site ? !order.Site.CanInteract(team) : !order.Upgrade || !order.Upgrade.CanManage(team)))
            {
                budget.CancelConstruction(Time.time);
                return false;
            }
            goal = order.Goal;
            if(Vector3.Distance(hero.transform.position, goal) > hero.Interaction.Range) return true;
            if(order.Site) HandleBuildTower(team, order.Site.SocketID, order.Type, LobbyManager.BotLoadout);
            else if(order.Upgrade.TryGetComponent<HealthController>(out var hp))
                HandleUpgradeTower(team, hp.EntityID, order.Level);
            if(_economyManager.GetTeamGold(team) < gold)
            {
                budget.Pending = default;
                budget.Record(order.Lane, Time.time);
            }
            else budget.CancelConstruction(Time.time);
            return false;
        }

        // BÜTÜN İŞLEMLER BURADA KONTROL EDİLİR
        internal void HandleActionRequest(CharacterCore hero, Models.MatchSeat seat, GameActionType actionType, int targetID, int extraData)
        {
            if(!IsHost || !hero || !hero.IsInitialized || hero.IsBot || hero.HealthController.IsDead ||
               hero.HealthController.CurrentHealth <= 0 || !hero.Interaction || hero.RealtimeView.realtime != _realtime ||
               hero.RealtimeView.ownerIDSelf != seat.controller || !_lobbyManager.Present(seat.controller)) return;
            Team   playerTeam = (Team)seat.team;
            string loadout    = seat.loadout;
            if(playerTeam != hero.PlayerTeam || playerTeam is not (Team.Blue or Team.Red)) return;

            switch(actionType)
            {
                case GameActionType.BuildTower:
                    if(!_sockets.TryGetValue(targetID, out var site) || !site || !hero.Interaction.InReach(site)) return;
                    HandleBuildTower(playerTeam, targetID, (TowerType)extraData, loadout);
                    break;
                case GameActionType.UpgradeTower:
                    if(!TryGetManagedTower(playerTeam, targetID, extraData, out var upgrade, out _) || !hero.Interaction.InReach(upgrade)) return;
                    HandleUpgradeTower(playerTeam, targetID, extraData);
                    break;
                case GameActionType.DestroyTower:
                    if(!TryGetManagedTower(playerTeam, targetID, extraData, out var sell, out _) || !hero.Interaction.InReach(sell)) return;
                    HandleDestroyTower(playerTeam, targetID, extraData);
                    break;
                case GameActionType.SpawnSpecialMinion:
                case GameActionType.QueueSpecialMinion:
                    if(!hero.Interaction.InReach(null, true)) return;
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
            if(!System.Enum.IsDefined(typeof(MinionType), requestedType)) return;
            uint cooldownKey = ((uint)playerTeam << 8) | (uint)requestedType;
            var  timers      = _match.State.cooldowns;
            if(timers.TryGetValue(cooldownKey, out var timer) && timer.until > _realtime.room.time) return;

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
            if(timer == null)
            {
                timer = new Models.SummonTimer();
                timers.Add(cooldownKey, timer);
            }
            timer.until = _realtime.room.time + SPECIAL_COOLDOWN_TIME;
            if(!nextWave) _waveManager.NotifySpecialSpawn(playerTeam, requestedType);
        }

        internal void AdoptTower(TowerController tower)
        {
            var sync = tower.GetComponent<TowerSync>();
            if(sync && _sockets.TryGetValue(sync.SocketID, out var site))
            {
                MatchAuthorityManager.Claim(_realtime, site.GetComponent<RealtimeView>());
                tower.SetSocket(site);
                _firstTower.Add(tower.OwnerTeam);
            }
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
    }
}
