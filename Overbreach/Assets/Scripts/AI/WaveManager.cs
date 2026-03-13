using Core.Data;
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
        [SerializeField] private float spawnInterval = 2f;

        [Header("Minion Data")]
        [SerializeField] private MinionData meleeMinionData;
        [SerializeField] private MinionData rangedMinionData;

        private MinionPool       _minionPool;
        private Realtime         _realtime;
        private IWaypointService _waypointService;

        [Inject]
        public void Construct(MinionPool minionPool, Realtime realtime, Interfaces.IWaypointService waypointService)
        {
            _minionPool      = minionPool;
            _realtime        = realtime;
            _waypointService = waypointService;
        }

        private void Update()
        {
            if(_realtime == null || _realtime.clientID != 0) return;

            if(Input.GetKeyDown(KeyCode.T))
                SpawnWaveForBothTeamsAsync(LaneType.Mid).Forget();
        }

        private async UniTaskVoid SpawnWaveForBothTeamsAsync(LaneType lane)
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

            for(int i = 0; i < 3; i++)
            {
                _minionPool.SpawnMinion(MinionType.Melee, Team.Blue, lane, blueSpawnPos, meleeMinionData);
                _minionPool.SpawnMinion(MinionType.Melee, Team.Red, lane, redSpawnPos, meleeMinionData);
                await UniTask.Delay(System.TimeSpan.FromSeconds(spawnInterval));
            }

            for(int i = 0; i < 3; i++)
            {
                _minionPool.SpawnMinion(MinionType.Ranged, Team.Blue, lane, blueSpawnPos, rangedMinionData);
                _minionPool.SpawnMinion(MinionType.Ranged, Team.Red, lane, redSpawnPos, rangedMinionData);
                await UniTask.Delay(System.TimeSpan.FromSeconds(spawnInterval));
            }
        }
    }
}
