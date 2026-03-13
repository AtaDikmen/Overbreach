using System.Collections.Generic;
using Character;
using Classes;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using Stats;
using UnityEngine;
using VContainer;

namespace AI
{
    public class MinionPool : MonoBehaviour
    {
        [Header("Pool Settings")]
        [SerializeField] private List<MinionPoolConfig> poolConfigs;

        private Realtime _realtime;

        private readonly Dictionary<MinionType, Queue<GameObject>> _pools = new Dictionary<MinionType, Queue<GameObject>>();

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void OnEnable()
        {
            if(_realtime != null)
                _realtime.didConnectToRoom += OnConnectedToRoom;
        }

        private void OnDisable()
        {
            if(_realtime != null)
                _realtime.didConnectToRoom -= OnConnectedToRoom;
        }

        private void OnConnectedToRoom(Realtime realtime)
        {
            if(_realtime.clientID == 0)
                PrewarmPoolsAsync().Forget();
        }

        private async UniTaskVoid PrewarmPoolsAsync()
        {
            var instantiateOptions = new Realtime.InstantiateOptions { ownedByClient = true, useInstance = _realtime };

            foreach(var config in poolConfigs)
            {
                _pools[config.Type] = new Queue<GameObject>();

                for(int i = 0; i < config.InitialPoolSize; i++)
                {
                    string     resourcePath = "Minions/" + config.Prefab.name;
                    GameObject minionObj    = Realtime.Instantiate(resourcePath, Vector3.zero, Quaternion.identity, instantiateOptions);

                    var syncComp = minionObj.GetComponent<MinionSync>();
                    if(syncComp != null) syncComp.SetActiveStatus(false);

                    _pools[config.Type].Enqueue(minionObj);

                    if(i % 3 == 0) await UniTask.Yield(PlayerLoopTiming.Update);
                }
            }
            Debug.Log("<color=green>[MinionPool]</color> Tüm minyon tipleri havuza eklendi.");
        }

        public GameObject SpawnMinion(MinionType type, Team team, LaneType lane, Vector3 spawnPosition, MinionData data)
        {
            if(_realtime.clientID != 0) return null;

            if(!_pools.ContainsKey(type))
            {
                Debug.LogError($"Havuzda {type} tipi bulunamadı!");
                return null;
            }

            GameObject        minionToSpawn = null;
            Queue<GameObject> targetPool    = _pools[type];

            if(targetPool.Count > 0)
                minionToSpawn = targetPool.Dequeue();
            else
            {
                GameObject prefab       = poolConfigs.Find(c => c.Type == type).Prefab;
                string     resourcePath = "Minions/" + prefab.name;
                minionToSpawn = Realtime.Instantiate(resourcePath, spawnPosition, Quaternion.identity, new Realtime.InstantiateOptions { ownedByClient = true, useInstance = _realtime });
            }

            var realtimeView = minionToSpawn.GetComponent<RealtimeView>();
            realtimeView.RequestOwnershipOfSelfAndChildren();

            minionToSpawn.transform.position = spawnPosition;

            var syncComp = minionToSpawn.GetComponent<MinionSync>();
            if(syncComp != null)
                syncComp.SetupSpawnData(team, lane, data.MaxHealth, MinionStateEnum.Walking);

            var brain = minionToSpawn.GetComponent<MinionAICore>();
            if(brain != null)
                brain.ResetBrain();

            var stats = minionToSpawn.GetComponent<StatsController>();
            if(stats != null && !stats.IsInitialized)
                stats.InitializeFromMinion(data);

            var health = minionToSpawn.GetComponent<HealthController>();
            if(health != null)
                health.Initialize();

            return minionToSpawn;
        }

        public void ReturnToPool(GameObject minion, MinionType type)
        {
            var syncComp = minion.GetComponent<MinionSync>();
            if(syncComp != null) syncComp.SetActiveStatus(false);

            if(_pools.TryGetValue(type, out Queue<GameObject> pool))
                pool.Enqueue(minion);
        }
    }
}
