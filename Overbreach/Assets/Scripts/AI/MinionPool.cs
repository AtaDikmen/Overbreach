using System.Collections;
using System.Collections.Generic;
using Character;
using Combat;
using Character.Combat;
using Core.Managers;
using Interfaces;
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

        private readonly Dictionary<MinionProjectile, MinionProjectilePool> _projectiles = new();

        public MinionProjectile RentProjectile(MinionProjectile prefab, Transform muzzle)
        {
            if(!_projectiles.TryGetValue(prefab, out var pool))
                _projectiles.Add(prefab, pool = new MinionProjectilePool(prefab, transform));
            return pool.Rent(muzzle.position, muzzle.rotation);
        }

        private readonly AttackSlots           _slots  = new();
        private readonly HashSet<MinionAICore> _active = new();

        private readonly HashSet<MinionAICore> _inCommand = new();
        private readonly HashSet<MinionAICore> _covered   = new();
        private readonly StatModifier          _march     = new(0.10f, StatModType.PercentAdd);
        private readonly StatModifier          _rally     = new(0.20f, StatModType.PercentAdd);
        private          float                 _nextAuraCheck;

        internal void CollectLiving(List<MinionAICore> result)
        {
            foreach(var unit in _active)
                if(Alive(unit) && unit.MinionSync.Team != Team.Neutral)
                    result.Add(unit);
        }

        private static bool Alive(MinionAICore unit) =>
            unit && unit.MinionSync.IsActive && unit.MinionSync.CurrentStateEnum != MinionStateEnum.Dead;

        private void Update()
        {
            if(_active.Count == 0 || Time.time < _nextAuraCheck) return;
            _nextAuraCheck = Time.time + 0.2f;
            _covered.Clear();
            foreach(var leader in _active)
            {
                if(!Alive(leader) || leader.MinionCombat.MinionType != MinionType.Commander) continue;
                foreach(var ally in _active)
                {
                    if(leader == ally || !Alive(ally) || ally.MinionSync.Team != leader.MinionSync.Team) continue;
                    if((ally.transform.position - leader.transform.position).sqrMagnitude >
                       MinionTactics.CommandRadius * MinionTactics.CommandRadius) continue;
                    _covered.Add(ally);
                    if(!_inCommand.Add(ally)) continue;
                    ally.Stats.MoveSpeed.AddModifier(_march);
                    ally.Stats.AttackSpeed.AddModifier(_rally);
                }
            }
            foreach(var ally in _inCommand)
            {
                if(!ally || _covered.Contains(ally)) continue;
                ally.Stats.MoveSpeed.RemoveModifier(_march);
                ally.Stats.AttackSpeed.RemoveModifier(_rally);
            }
            _inCommand.IntersectWith(_covered);
        }

        private void OnEnable()  => CombatBroadcaster.OnGlobalDamageEvent += DefendAlly;
        private void OnDisable() => CombatBroadcaster.OnGlobalDamageEvent -= DefendAlly;

        private void DefendAlly(int attackerId, int victimId, float damage, bool critical, DamageType type)
        {
            if(_active.Count == 0 || damage <= 0 || _realtime == null || !Core.Managers.MatchAuthorityManager.IsHost(_realtime)) return;
            var attacker = EntityRegistry.GetTransform(attackerId);
            if(!attacker || !attacker.TryGetComponent<CharacterCore>(out _)) return;
            var victim = EntityRegistry.GetTransform(victimId);
            if(!victim || !victim.TryGetComponent<CharacterCore>(out _)) return;
            var team  = victim.GetComponent<ITeamable>()?.Team ?? Team.Neutral;
            var enemy = attacker.GetComponent<ITeamable>()?.Team ?? Team.Neutral;
            if(team == Team.Neutral || enemy == Team.Neutral || enemy == team) return;

            foreach(var unit in _active)
                if(unit != null && unit.MinionSync.Team == team && unit.MinionSync.CurrentStateEnum != MinionStateEnum.Dead)
                    unit.Targeting.Provoke(attackerId, attacker.position, victim.position);
        }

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
            if(Core.Managers.MatchAuthorityManager.IsHost(realtime) && _prewarm == null)
                _prewarm = StartCoroutine(PrewarmPools());
        }

        private void HandleDisconnected(Realtime realtime)
        {
            if(_prewarm != null) StopCoroutine(_prewarm);
            _prewarm = null;
            foreach(var unit in _active)
                if(unit != null)
                    unit.Targeting.Reset();
            _active.Clear();
            _inCommand.Clear();
            _covered.Clear();
            foreach(var pool in _projectiles.Values) pool.RecallAll();
            foreach(var pool in _pools.Values) pool.Clear();
        }

        internal void Adopt(MinionAICore unit)
        {
            if(_active.Contains(unit)) return;
            var data = unit.MinionCombat.Data;
            if(!data || !_pools.TryGetValue(data.Type, out var pool) || pool.Contains(unit.gameObject)) return;
            var hp = unit.GetComponent<HealthController>();
            if(!Alive(unit) || hp.IsDead)
            {
                // Don't replay a dead minion's reward when its old return timer was lost.
                unit.MinionSync.SetActiveStatus(false);
                unit.Agent.enabled = false;
                pool.Enqueue(unit.gameObject);
                return;
            }
            unit.ResumeAuthority(_slots, hp);
            _active.Add(unit);
        }

        private IEnumerator PrewarmPools()
        {
            var instantiateOptions = new Realtime.InstantiateOptions { ownedByClient = true, destroyWhenOwnerLeaves = false, preventOwnershipTakeover = true, useInstance = _realtime };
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
                    if(!_realtime.connected || !Core.Managers.MatchAuthorityManager.IsHost(_realtime)) yield break;
                    var minionObj = Realtime.Instantiate(resource, Vector3.zero, Quaternion.identity, instantiateOptions);
                    created++;
                    if(minionObj == null) continue;

                    var syncComp = minionObj.GetComponent<MinionSync>();
                    if(syncComp != null) syncComp.SetActiveStatus(false);

                    minionObj.GetComponent<NavMeshAgent>().enabled = false;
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

            if(!_realtime.connected || !Core.Managers.MatchAuthorityManager.IsHost(_realtime)) return null;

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
                var prefab = poolConfigs.Find(c => c.Type == type)?.Prefab;
                if(prefab == null) return null;
                minionToSpawn = Realtime.Instantiate("Minions/" + prefab.name, spawnPosition, Quaternion.identity, new Realtime.InstantiateOptions { ownedByClient = true, destroyWhenOwnerLeaves = false, preventOwnershipTakeover = true, useInstance = _realtime });
            }

            if(minionToSpawn == null) return null;
            var realtimeView = minionToSpawn.GetComponent<RealtimeView>();
            realtimeView.RequestOwnershipOfSelfAndChildren();

            var agent  = minionToSpawn.GetComponent<NavMeshAgent>();
            var sync   = minionToSpawn.GetComponent<MinionSync>();
            var stats  = minionToSpawn.GetComponent<StatsController>();
            var combat = minionToSpawn.GetComponent<MinionCombat>();
            var health = minionToSpawn.GetComponent<HealthController>();
            var brain  = minionToSpawn.GetComponent<MinionAICore>();

            agent.enabled = false;
            minionToSpawn.transform.SetPositionAndRotation(spawnPosition, Quaternion.identity);
            agent.enabled = true;
            if(!agent.Warp(spawnPosition))
            {
                agent.enabled = false;
                targetPool.Enqueue(minionToSpawn);
                return null;
            }

            if(!stats.IsInitialized) stats.Initialize(data.Stats);
            else minionToSpawn.GetComponent<StatusEffectController>()?.ResetForPool();
            combat.InitializeCombat(data);
            health.Initialize();
            brain.InitializeStaticData(data);
            sync.SetupSpawnData(team, lane, data.Stats.MaxHealth, MinionStateEnum.Walking);
            if(!sync.IsActive)
            {
                agent.enabled = false;
                targetPool.Enqueue(minionToSpawn);
                return null;
            }
            brain.ResetBrain(_slots);
            _active.Add(brain);

            return minionToSpawn;
        }

        public void ReturnToPool(GameObject minion, MinionType type)
        {
            var syncComp = minion.GetComponent<MinionSync>();
            if(syncComp == null || !syncComp.IsActive) return;
            var brain = minion.GetComponent<MinionAICore>();
            _active.Remove(brain);
            _inCommand.Remove(brain);
            brain.Targeting?.Reset();
            syncComp.SetActiveStatus(false);
            minion.GetComponent<MinionCombat>().StopAttack();
            minion.GetComponent<StatusEffectController>()?.ResetForPool();

            if(_pools.TryGetValue(type, out Queue<GameObject> pool))
                pool.Enqueue(minion);
        }
    }
}
