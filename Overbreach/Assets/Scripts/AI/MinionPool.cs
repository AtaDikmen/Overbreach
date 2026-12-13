using System.Collections;
using System.Collections.Generic;
using Character;
using Classes;
using Core;
using Core.Data;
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

        private       Realtime  _realtime;
        private       Coroutine _prewarm;
        private const int       CreatesPerFrame = 2;

        private readonly Dictionary<MinionType, Queue<GameObject>> _pools = new Dictionary<MinionType, Queue<GameObject>>();

        private void Awake()
        {
            // All queues must exist even if the first wave starts during prewarming.
            foreach(var config in poolConfigs)
                _pools[config.Type] = new Queue<GameObject>(config.InitialPoolSize);
        }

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

            if(_realtime == null) return;
            _realtime.didConnectToRoom      += HandleConnected;
            _realtime.didDisconnectFromRoom += HandleDisconnected;
            if(_realtime.connected) HandleConnected(_realtime);
        }

        private void OnDestroy()
        {
            if(_realtime == null) return;
            _realtime.didConnectToRoom      -= HandleConnected;
            _realtime.didDisconnectFromRoom -= HandleDisconnected;
        }

        private void HandleConnected(Realtime realtime)
        {
            if(realtime.clientID == 0 && _prewarm == null)
                _prewarm = StartCoroutine(PrewarmPools());
        }

        private void HandleDisconnected(Realtime realtime)
        {
            if(_prewarm != null) StopCoroutine(_prewarm);
            _prewarm = null;
            foreach(var pool in _pools.Values) pool.Clear();
        }

        private IEnumerator PrewarmPools()
        {
            var instantiateOptions = new Realtime.InstantiateOptions { ownedByClient = true, useInstance = _realtime };
            int created            = 0;
            foreach(var config in poolConfigs)
            {
                if(config.InitialPoolSize <= 0) continue;
                string resource = "Minions/" + config.Prefab.name;
                for(int i = 0; i < config.InitialPoolSize; i++)
                {
                    if(created == CreatesPerFrame)
                    {
                        yield return null;
                        created = 0;
                    }
                    if(!_realtime.connected || _realtime.clientID != 0) yield break;
                    var minionObj = Realtime.Instantiate(resource, Vector3.zero, Quaternion.identity, instantiateOptions);
                    created++;
                    if(minionObj == null) continue;

                    var syncComp = minionObj.GetComponent<MinionSync>();
                    if(syncComp != null) syncComp.SetActiveStatus(false);

                    _pools[config.Type].Enqueue(minionObj);
                }
            }
        }

        public GameObject SpawnMinion(MinionType type, Team team, LaneType lane, Vector3 spawnPosition, MinionData data)
        {
            if(_realtime == null)
            {
                Debug.LogError("[MinionPool] Realtime referansı bulunamadı!");
                return null;
            }

            if(!_realtime.connected || _realtime.clientID != 0) return null;

            if(!_pools.ContainsKey(type))
            {
                Debug.LogError($"Havuzda {type} tipi bulunamadı!");
                return null;
            }

            GameObject minionToSpawn = null;
            var        targetPool    = _pools[type];

            while(targetPool.Count > 0 && minionToSpawn == null)
                minionToSpawn = targetPool.Dequeue();
            if(minionToSpawn == null)
            {
                var prefab = poolConfigs.Find(c => c.Type == type).Prefab;
                minionToSpawn = Realtime.Instantiate("Minions/" + prefab.name, spawnPosition, Quaternion.identity, new Realtime.InstantiateOptions { ownedByClient = true, useInstance = _realtime });
            }

            if(minionToSpawn == null) return null;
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
