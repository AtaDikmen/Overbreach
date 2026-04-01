using System.Collections.Generic;
using Character;
using Classes;
using Core;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using Stats;
using UnityEngine;
using UnityEngine.AI;
using VContainer;
using VContainer.Unity;

namespace AI
{
    public class MinionPool : MonoBehaviour
    {
        [Header("Pool Settings")]
        [SerializeField] private List<MinionPoolConfig> poolConfigs;

        private Realtime _realtime;
        private bool     _isPrewarmed = false;

        private readonly Dictionary<MinionType, Queue<GameObject>> _pools = new Dictionary<MinionType, Queue<GameObject>>();

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Start()
        {
            // KORUMA 1: Eğer VContainer Inject edemediyse manuel olarak zorla alalım.
            if(_realtime == null)
            {
                var scope = LifetimeScope.Find<GameLifetimeScope>();
                if(scope != null && scope.Container != null)
                {
                    scope.Container.Inject(this);
                }
            }

            // Eğer bağlıysak ve Master Client (Host) isek doğrudan havuzu doldurmaya başla.
            if(_realtime != null && _realtime.connected && _realtime.clientID == 0)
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
                    var minionObj = Realtime.Instantiate("Minions/" + config.Prefab.name, Vector3.zero, Quaternion.identity, instantiateOptions);

                    var syncComp = minionObj.GetComponent<MinionSync>();
                    if(syncComp != null) syncComp.SetActiveStatus(false);

                    _pools[config.Type].Enqueue(minionObj);

                    if(i % 3 == 0) await UniTask.Yield(PlayerLoopTiming.Update);
                }
            }
            _isPrewarmed = true;
            Debug.Log("<color=green>[MinionPool]</color> Tüm minyon tipleri havuza eklendi.");
        }

        public GameObject SpawnMinion(MinionType type, Team team, LaneType lane, Vector3 spawnPosition, MinionData data)
        {
            if(_realtime == null)
            {
                Debug.LogError("[MinionPool] Realtime referansı bulunamadı!");
                return null;
            }

            if(_realtime.clientID != 0) return null;

            if(!_pools.ContainsKey(type))
            {
                Debug.LogError($"Havuzda {type} tipi bulunamadı!");
                return null;
            }

            GameObject minionToSpawn = null;
            var        targetPool    = _pools[type];

            if(targetPool.Count > 0)
                minionToSpawn = targetPool.Dequeue();
            else
            {
                var prefab = poolConfigs.Find(c => c.Type == type).Prefab;
                minionToSpawn = Realtime.Instantiate("Minions/" + prefab.name, spawnPosition, Quaternion.identity, new Realtime.InstantiateOptions { ownedByClient = true, useInstance = _realtime });
            }

            var realtimeView = minionToSpawn.GetComponent<RealtimeView>();
            realtimeView.RequestOwnershipOfSelfAndChildren();

            minionToSpawn.transform.position = spawnPosition;
            var agent = minionToSpawn.GetComponent<NavMeshAgent>();
            if(agent != null)
            {
                agent.enabled                    = false;
                minionToSpawn.transform.position = spawnPosition;
                agent.enabled                    = true;
                agent.Warp(spawnPosition);
            }
            else
                minionToSpawn.transform.position = spawnPosition;

            var syncComp = minionToSpawn.GetComponent<MinionSync>();
            syncComp?.SetupSpawnData(team, lane, data.Stats.MaxHealth, MinionStateEnum.Walking);

            var stats = minionToSpawn.GetComponent<StatsController>();
            if(stats != null && !stats.IsInitialized)
                stats.Initialize(data.Stats);

            var combat = minionToSpawn.GetComponent<MinionCombat>();
            combat?.InitializeCombat(data);

            var health = minionToSpawn.GetComponent<HealthController>();
            health?.Initialize();
            health?.Resurrect();

            var brain = minionToSpawn.GetComponent<MinionAICore>();
            brain?.InitializeStaticData(data);
            brain?.ResetBrain();

            return minionToSpawn;
        }

        public void ReturnToPool(GameObject minion, MinionType type)
        {
            var syncComp = minion.GetComponent<MinionSync>();
            syncComp?.SetActiveStatus(false);

            if(_pools.TryGetValue(type, out Queue<GameObject> pool))
                pool.Enqueue(minion);
        }
    }
}
