using System;
using System.Collections.Generic;
using Models;
using Core.Data;
using Core.Managers;
using UnityEngine;
using VContainer;
using Enums;
using Interfaces;
using Normal.Realtime;

namespace AI
{
    public class WaveManager : MonoBehaviour
    {
        [Header("Wave Settings")]
        [SerializeField] private float waveInterval = 30f;
        [SerializeField] private float spawnInterval = 2f;

        [Header("Minion Data")]
        [SerializeField] private MinionData meleeMinionData;
        [SerializeField] private MinionData rangedMinionData;
        [Inject]         private MinionDB   _minionDB;

        private MinionPool                 _minionPool;
        private Realtime                   _realtime;
        private IWaypointService           _waypointService;
        private MatchManager               _matchManager;
        private NetworkNotificationManager _notificationManager;

        private          EconomyManager _economyManager;
        private const    int            StepsPerWave = 6;
        private readonly List<uint>     _dispatch    = new();

        [Inject]
        public void Construct(MinionPool minionPool, Realtime realtime, IWaypointService waypointService, MatchManager matchManager, NetworkNotificationManager notificationManager, EconomyManager economyManager)
        {
            _minionPool          = minionPool;
            _realtime            = realtime;
            _waypointService     = waypointService;
            _matchManager        = matchManager;
            _notificationManager = notificationManager;
            _economyManager      = economyManager;
        }

        private void Update()
        {
            if(!_matchManager || _matchManager.CurrentState != MatchState.InGame ||
               !_matchManager.CanSimulate) return;

            // Each step spawns a pair per lane. A new owner resumes mid-wave from room time.
            var   state = _matchManager.State;
            int   index = state.waveStep;
            int   step  = index % StepsPerWave;
            float due   = (index / StepsPerWave) * waveInterval + step * spawnInterval;
            if(_matchManager.StateElapsed < due) return;
            if(step == 0) DispatchOrders(state);

            var data = step < 3 ? meleeMinionData : rangedMinionData;
            SpawnPair(LaneType.Top, data);
            SpawnPair(LaneType.Mid, data);
            SpawnPair(LaneType.Bottom, data);
            state.waveStep = index + 1;
        }

        private void SpawnPair(LaneType lane, MinionData data)
        {
            int count = _waypointService.GetWaypointCount(lane);
            if(count < 4) return;
            var blue = _waypointService.GetWaypoint(lane, 1);
            var red  = _waypointService.GetWaypoint(lane, count - 2);
            if(blue.HasValue) _minionPool.SpawnMinion(data.Type, Team.Blue, lane, blue.Value, data);
            if(red.HasValue) _minionPool.SpawnMinion(data.Type, Team.Red, lane, red.Value, data);
        }

        private void DispatchOrders(MatchStateModel state)
        {
            _dispatch.Clear();
            foreach(var pair in state.orders) _dispatch.Add(pair.Key);
            _dispatch.Sort();
            foreach(uint key in _dispatch)
            {
                if(!state.orders.TryGetValue(key, out var order)) continue;
                var team = (Team)order.team;
                var type = (MinionType)order.type;
                state.orders.Remove(key);
                bool spawned = false;
                try
                {
                    spawned = TrySpawnSpecialMinionHost(team, type, (LaneType)order.lane, false);
                    if(spawned) NotifySpecialSpawn(team, type);
                }
                catch(Exception exception)
                {
                    Debug.LogException(exception);
                }
                finally
                {
                    if(!spawned) _economyManager.TryAddGoldHost(team, order.cost);
                }
            }
        }

        internal bool HasQueuedSpecial(Team team)
        {
            if(_matchManager.State == null) return false;
            foreach(var pair in _matchManager.State.orders)
                if(pair.Value.team == (int)team)
                    return true;
            return false;
        }

        private MinionData SpecialData(MinionType type)
        {
            var data = _minionDB?.GetMinionData(type);
            return data != null && data.Category == MinionCategory.Special ? data : null;
        }

        public int GetSpecialMinionCost(MinionType type, string loadout)
        {
            var data = SpecialData(type);
            return data != null && _minionDB.ResolveLoadout(loadout).Contains(data) ? data.Cost : 0;
        }

        public bool TrySpawnSpecialMinionHost(Team team, MinionType type, LaneType lane, bool nextWave)
        {
            if(_minionPool == null || _waypointService == null) return false;
            if(_realtime == null || !Core.Managers.MatchAuthorityManager.IsHost(_realtime) || team is not (Team.Blue or Team.Red)) return false;

            var dataToSpawn = SpecialData(type);

            if(dataToSpawn == null) return false;

            int waypointCount = _waypointService.GetWaypointCount(lane);
            if(waypointCount < 4) return false;

            int index    = team == Team.Blue ? 1 : waypointCount - 2;
            var spawnPos = _waypointService.GetWaypoint(lane, index);
            if(!spawnPos.HasValue) return false;

            if(nextWave)
            {
                if(_matchManager.CurrentState != MatchState.InGame) return false;
                var state = _matchManager.State;
                state.orders.Add(state.nextOrder++, new ReinforcementOrder
                                                    {
                                                        team = (int)team, type = (int)type, lane = (int)lane, cost = dataToSpawn.Cost
                                                    });
                return true;
            }

            if(_minionPool.SpawnMinion(type, team, lane, spawnPos.Value, dataToSpawn) == null)
                return false;

            Debug.Log($"<color=magenta>[WaveManager]</color> {team} Takımı için {type} ({lane}) sahaya sürüldü!");

            return true;
        }

        public void NotifySpecialSpawn(Team team, MinionType type)
        {
            var notifyType = GetNotificationTypeForMinion(type);
            if(notifyType != NotificationType.None)
                _notificationManager?.BroadcastNotification(notifyType, team);
        }

        private NotificationType GetNotificationTypeForMinion(MinionType type)
        {
            return type switch
                   {
                       MinionType.Golem        => NotificationType.GolemSpawned,
                       MinionType.Healer       => NotificationType.HealerDroneSpawned,
                       MinionType.Caraxes      => NotificationType.CaraxesSpawned,
                       MinionType.Commander    => NotificationType.CommanderSpawned,
                       MinionType.Sharpshooter => NotificationType.SharpshooterSpawned,
                       MinionType.Assassin     => NotificationType.AssassinSpawned,
                       MinionType.Berserker    => NotificationType.BerserkerSpawned,
                       _                       => NotificationType.None
                   };
        }
    }
}
