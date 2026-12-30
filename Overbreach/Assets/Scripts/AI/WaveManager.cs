using System;
using System.Collections.Generic;
using System.Threading;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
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

        private          EconomyManager                                               _economyManager;
        private readonly Queue<(Team Team, MinionType Type, LaneType Lane, int Cost)> _orders = new();
        private          CancellationTokenSource                                      _waveCts;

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

        private void OnEnable()
        {
            if(_matchManager != null)
                _matchManager.OnMatchStateChanged += HandleMatchStateChanged;
        }

        private void OnDisable()
        {
            if(_matchManager != null)
                _matchManager.OnMatchStateChanged -= HandleMatchStateChanged;

            StopWaveSpawner();
        }

        private void HandleMatchStateChanged(MatchState newState)
        {
            if(_realtime == null || _realtime.clientID != 0) return;

            if(newState == MatchState.InGame)
            {
                StartWaveSpawner();
            }
            else if(newState is MatchState.EndGame or MatchState.Offline)
            {
                StopWaveSpawner();
            }
        }

        private void StartWaveSpawner()
        {
            StopWaveSpawner();
            _waveCts = new CancellationTokenSource();

            Debug.Log($"<color=green>[WaveManager]</color> Otomatik minyon dalgaları başlatıldı. Hedef süre: {waveInterval} saniye.");
            WaveLoopAsync(_waveCts.Token).Forget();
        }

        private void StopWaveSpawner()
        {
            while(_orders.Count > 0)
            {
                var order = _orders.Dequeue();
                if(_realtime != null && _realtime.connected && _economyManager != null)
                    _economyManager.TryAddGoldHost(order.Team, order.Cost);
            }

            if(_waveCts != null)
            {
                _waveCts.Cancel();
                _waveCts.Dispose();
                _waveCts = null;
                Debug.Log("<color=yellow>[WaveManager]</color> Minyon dalgaları durduruldu.");
            }
        }

        private async UniTaskVoid WaveLoopAsync(CancellationToken token)
        {
            while(!token.IsCancellationRequested && _matchManager.CurrentState == MatchState.InGame)
            {
                DispatchOrders();
                SpawnWaveForBothTeamsAsync(LaneType.Top, token).Forget();
                SpawnWaveForBothTeamsAsync(LaneType.Mid, token).Forget();
                SpawnWaveForBothTeamsAsync(LaneType.Bottom, token).Forget();
                await UniTask.Delay(TimeSpan.FromSeconds(waveInterval), cancellationToken: token);
            }
        }

        private async UniTaskVoid SpawnWaveForBothTeamsAsync(LaneType lane, CancellationToken token)
        {
            if(_minionPool == null || _waypointService == null) return;

            int waypointCount = _waypointService.GetWaypointCount(lane);

            if(waypointCount < 4)
            {
                Debug.LogError($"{lane} koridorunda yeterli Waypoint yok! En az 4 nokta gereklidir.");
                return;
            }

            Vector3 blueSpawnPos = _waypointService.GetWaypoint(lane, 1) ?? Vector3.zero;
            Vector3 redSpawnPos  = _waypointService.GetWaypoint(lane, waypointCount - 2) ?? Vector3.zero;

            Debug.Log($"<color=cyan>[WaveManager]</color> {lane} koridorunda minyonlar spawnlanıyor...");

            try
            {
                for(int i = 0; i < 3; i++)
                {
                    token.ThrowIfCancellationRequested();
                    _minionPool.SpawnMinion(MinionType.Fighter, Team.Blue, lane, blueSpawnPos, meleeMinionData);
                    _minionPool.SpawnMinion(MinionType.Fighter, Team.Red, lane, redSpawnPos, meleeMinionData);
                    await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
                }

                for(int i = 0; i < 3; i++)
                {
                    token.ThrowIfCancellationRequested();
                    _minionPool.SpawnMinion(MinionType.Mage, Team.Blue, lane, blueSpawnPos, rangedMinionData);
                    _minionPool.SpawnMinion(MinionType.Mage, Team.Red, lane, redSpawnPos, rangedMinionData);
                    await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
                }
            }
            catch(OperationCanceledException)
            {
                Debug.Log("[WaveManager] Dalga spawn işlemi iptal edildi.");
            }
        }

        private void DispatchOrders()
        {
            for(int remaining = _orders.Count; remaining > 0; remaining--)
            {
                var  order   = _orders.Dequeue();
                bool spawned = false;
                try
                {
                    spawned = TrySpawnSpecialMinionHost(order.Team, order.Type, order.Lane, false);
                    if(spawned) NotifySpecialSpawn(order.Team, order.Type);
                }
                catch(Exception exception)
                {
                    Debug.LogException(exception);
                }
                finally
                {
                    if(!spawned) _economyManager.TryAddGoldHost(order.Team, order.Cost);
                }
            }
        }

        internal bool HasQueuedSpecial(Team team)
        {
            foreach(var order in _orders)
                if(order.Team == team)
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
            if(_realtime == null || _realtime.clientID != 0 || team is not (Team.Blue or Team.Red)) return false;

            var dataToSpawn = SpecialData(type);

            if(dataToSpawn == null) return false;

            int waypointCount = _waypointService.GetWaypointCount(lane);
            if(waypointCount < 4) return false;

            int index    = team == Team.Blue ? 1 : waypointCount - 2;
            var spawnPos = _waypointService.GetWaypoint(lane, index);
            if(!spawnPos.HasValue) return false;

            if(nextWave)
            {
                if(_waveCts == null || _waveCts.IsCancellationRequested) return false;
                _orders.Enqueue((team, type, lane, dataToSpawn.Cost));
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
