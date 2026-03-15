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

        private MinionPool       _minionPool;
        private Realtime         _realtime;
        private IWaypointService _waypointService;
        private MatchManager     _matchManager;

        private CancellationTokenSource _waveCts;

        [Inject]
        public void Construct(MinionPool minionPool, Realtime realtime, IWaypointService waypointService, MatchManager matchManager)
        {
            _minionPool      = minionPool;
            _realtime        = realtime;
            _waypointService = waypointService;
            _matchManager    = matchManager;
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
            StopWaveSpawner(); // Mevcut bir döngü varsa önce temizle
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
            // Oyun bitene kadar veya döngü iptal edilene kadar çalışır
            while(!token.IsCancellationRequested && _matchManager.CurrentState == MatchState.InGame)
            {
                // TODO: İleride Top, Mid, Bot olarak tüm koridorlara aynı anda göndermek için burayı genişletebiliriz.
                // Şimdilik sadece Mid lane'e gönderiyoruz.
                SpawnWaveForBothTeamsAsync(LaneType.Mid, token).Forget();

                // Bir sonraki dalgaya kadar 30 saniye bekle
                await UniTask.Delay(TimeSpan.FromSeconds(waveInterval), cancellationToken: token);
            }
        }

        private async UniTaskVoid SpawnWaveForBothTeamsAsync(LaneType lane, CancellationToken token)
        {
            if(_minionPool == null || _waypointService == null) return;

            int waypointCount = _waypointService.GetWaypointCount(lane);
            if(waypointCount == 0)
            {
                Debug.LogError($"{lane} koridorunda hiç Waypoint yok!");
                return;
            }

            // Mavi takım 0. Waypoint'ten (Kendi üssünden) başlar
            Vector3 blueSpawnPos = _waypointService.GetWaypoint(lane, 0) ?? Vector3.zero;

            // Kırmızı takım SON Waypoint'ten (Kendi üssünden) başlar
            Vector3 redSpawnPos = _waypointService.GetWaypoint(lane, waypointCount - 1) ?? Vector3.zero;

            Debug.Log($"<color=cyan>[WaveManager]</color> {lane} koridorunda çarpışma dalgası başlatılıyor...");

            try
            {
                // 3 Yakın Dövüşçü (Melee) Minyon
                for(int i = 0; i < 3; i++)
                {
                    token.ThrowIfCancellationRequested();

                    _minionPool.SpawnMinion(MinionType.Melee, Team.Blue, lane, blueSpawnPos, meleeMinionData);
                    _minionPool.SpawnMinion(MinionType.Melee, Team.Red, lane, redSpawnPos, meleeMinionData);

                    await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
                }

                // 3 Menzilli (Ranged) Minyon
                for(int i = 0; i < 3; i++)
                {
                    token.ThrowIfCancellationRequested();

                    _minionPool.SpawnMinion(MinionType.Ranged, Team.Blue, lane, blueSpawnPos, rangedMinionData);
                    _minionPool.SpawnMinion(MinionType.Ranged, Team.Red, lane, redSpawnPos, rangedMinionData);

                    await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
                }
            }
            catch(OperationCanceledException)
            {
                Debug.Log("[WaveManager] Dalga spawn işlemi iptal edildi.");
            }
        }
    }
}
