using System;
using System.Threading;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer;
using Enums;
using Interfaces;
using Normal.Realtime;
using UnityEngine.Serialization;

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
        [SerializeField] private MinionData golemData;
        [SerializeField] private MinionData healerData;
        [FormerlySerializedAs("caraxedData")]
        [FormerlySerializedAs("dragonData")]
        [SerializeField] private MinionData caraxesData;

        private MinionPool                 _minionPool;
        private Realtime                   _realtime;
        private IWaypointService           _waypointService;
        private MatchManager               _matchManager;
        private NetworkNotificationManager _notificationManager;

        private CancellationTokenSource _waveCts;

        [Inject]
        public void Construct(MinionPool minionPool, Realtime realtime, IWaypointService waypointService, MatchManager matchManager, NetworkNotificationManager notificationManager)
        {
            _minionPool          = minionPool;
            _realtime            = realtime;
            _waypointService     = waypointService;
            _matchManager        = matchManager;
            _notificationManager = notificationManager;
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

        public int GetSpecialMinionCost(MinionType type)
        {
            if(type == MinionType.Golem && golemData != null)
                return golemData.Cost;
            if(type == MinionType.Healer && healerData != null)
                return healerData.Cost;
            if(type == MinionType.Caraxes && caraxesData != null)
                return caraxesData.Cost;

            return 0;
        }

        public void SpawnSpecialMinionHost(Team team, MinionType type, LaneType lane)
        {
            if(_minionPool == null || _waypointService == null) return;
            if(_realtime.clientID != 0) return;

            var dataToSpawn = type switch
                              {
                                  MinionType.Golem   => golemData,
                                  MinionType.Healer  => healerData,
                                  MinionType.Caraxes => caraxesData,
                                  _                  => null
                              };

            if(dataToSpawn == null) return;

            int waypointCount = _waypointService.GetWaypointCount(lane);
            if(waypointCount < 4) return;

            var spawnPos = team switch
                           {
                               Team.Blue => _waypointService.GetWaypoint(lane, 1) ?? Vector3.zero,
                               Team.Red  => _waypointService.GetWaypoint(lane, waypointCount - 2) ?? Vector3.zero,
                               _         => Vector3.zero
                           };

            Debug.Log($"<color=magenta>[WaveManager]</color> {team} Takımı için {type} ({lane}) sahaya sürüldü!");

            _minionPool.SpawnMinion(type, team, lane, spawnPos, dataToSpawn);

            var notifyType = GetNotificationTypeForMinion(type);
            if(notifyType != NotificationType.None)
                _notificationManager.BroadcastNotification(notifyType, team);
        }

        private NotificationType GetNotificationTypeForMinion(MinionType type)
        {
            return type switch
                   {
                       MinionType.Golem   => NotificationType.GolemSpawned,
                       MinionType.Healer  => NotificationType.HealerDroneSpawned,
                       MinionType.Caraxes => NotificationType.CaraxesSpawned,
                       _                  => NotificationType.None
                   };
        }
    }
}
