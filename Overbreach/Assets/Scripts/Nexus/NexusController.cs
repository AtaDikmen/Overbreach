using Character;
using Character.Combat;
using Character.Combat.Projectile;
using Core;
using Core.Managers;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEngine;
using VContainer;
using VFX;
using Cysharp.Threading.Tasks;
using System.Threading;
using Combat.Projectile;
using Core.Data;
using Models;

namespace Nexus
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(StatsController))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    [RequireComponent(typeof(NetworkDependencyInjector))]
    public class NexusController : RealtimeComponent<NexusModel>, ITeamable
    {
        [Header("Data")]
        [SerializeField] private NexusData nexusData;
        [SerializeField] private Transform firePoint;

        [Header("Settings")]
        [SerializeField] private LayerMask enemyLayer;

        // --- Dependencies ---
        private StatsController   _stats;
        private HealthController  _health;
        private CombatBroadcaster _broadcaster;
        private RealtimeView      _realtimeView;
        private NetworkVfxManager _vfxManager;
        private MatchManager      _matchManager;

        // --- State ---
        private Transform _currentTarget;
        private float     _lastAttackTime;
        private float     _attackRange;
        private int       _playerLayer;
        private bool      _isAggroLockedOnPlayer;

        // --- Optimizations ---
        private          float                   _targetScanTimer;
        private const    float                   TargetScanInterval = 0.25f;
        private readonly Collider[]              _hitResults        = new Collider[20];
        private          CancellationTokenSource _destroyCts;

        public Team Team => model != null ? (Team)model.team : Team.Neutral;

        [Inject]
        public void Construct(NetworkVfxManager vfxManager, MatchManager matchManager)
        {
            _vfxManager   = vfxManager;
            _matchManager = matchManager;
        }

        private void Awake()
        {
            _stats        = GetComponent<StatsController>();
            _health       = GetComponent<HealthController>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _realtimeView = GetComponent<RealtimeView>();

            _playerLayer = LayerMask.NameToLayer("Player");
        }

        private void OnEnable()
        {
            if(_health != null)
                _health.OnDeath.AddListener(HandleNexusDeath);

            _destroyCts = new CancellationTokenSource();

            CombatBroadcaster.OnGlobalDamageEvent += HandleGlobalDamage;
        }

        private void OnDisable()
        {
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleNexusDeath);

            _destroyCts?.Cancel();
            _destroyCts?.Dispose();

            CombatBroadcaster.OnGlobalDamageEvent -= HandleGlobalDamage;
        }

        protected override void OnRealtimeModelReplaced(NexusModel previousModel, NexusModel currentModel)
        {
            if(currentModel is { isFreshModel: true })
                currentModel.team = (uint)Team.Neutral;
        }

        public void InitializeNexus(Team team)
        {
            if(model != null)
                model.team = (uint)team;

            if(nexusData != null)
            {
                _stats.Initialize(nexusData.Stats);
                _health.Initialize();
                _attackRange = nexusData.AttackRange;
            }
        }

        internal void ResumeAuthority()
        {
            if(!_stats.IsInitialized) _stats.Initialize(nexusData.Stats);
            _health.Initialize(preserveHealth: true);
            _attackRange = nexusData.AttackRange;
            if(_health.IsDead) HandleNexusDeath();
        }

        private void Update()
        {
            if(!_realtimeView.isOwnedLocallySelf || _health.IsDead) return;

            if(_isAggroLockedOnPlayer && !IsValidTarget(_currentTarget))
            {
                _isAggroLockedOnPlayer = false;
                _currentTarget         = null;
            }

            _targetScanTimer -= Time.deltaTime;
            if(_targetScanTimer <= 0f)
            {
                FindTarget();
                _targetScanTimer = TargetScanInterval;
            }

            if(_currentTarget != null)
                TryAttack();
        }

        private void FindTarget()
        {
            if(_isAggroLockedOnPlayer && IsValidTarget(_currentTarget)) return;

            bool hasValidTarget        = IsValidTarget(_currentTarget);
            bool isCurrentTargetPlayer = hasValidTarget && _currentTarget.gameObject.layer == _playerLayer;

            if(hasValidTarget && !isCurrentTargetPlayer) return;

            _currentTarget         = null;
            _isAggroLockedOnPlayer = false;

            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _attackRange, _hitResults, enemyLayer);

            Transform bestMinion = null;
            float     minionDist = Mathf.Infinity;
            Transform bestPlayer = null;
            float     playerDist = Mathf.Infinity;

            for(int i = 0; i < hitCount; i++)
            {
                var hitCollider = _hitResults[i];
                if(hitCollider.transform == transform) continue;

                var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                if(targetHealth != null && !targetHealth.IsDead)
                {
                    if(IsEnemy(hitCollider.transform))
                    {
                        float dist     = Vector3.Distance(transform.position, hitCollider.transform.position);
                        bool  isPlayer = hitCollider.gameObject.layer == _playerLayer;

                        if(isPlayer)
                        {
                            if(dist < playerDist)
                            {
                                playerDist = dist;
                                bestPlayer = hitCollider.transform;
                            }
                        }
                        else
                        {
                            if(dist < minionDist)
                            {
                                minionDist = dist;
                                bestMinion = hitCollider.transform;
                            }
                        }
                    }
                }
            }

            _currentTarget = bestMinion != null ? bestMinion : bestPlayer;
        }

        private bool IsEnemy(Transform target)
        {
            var teamable = target.GetComponentInParent<ITeamable>();
            if(teamable != null)
                return teamable.Team != Team.Neutral && teamable.Team != Team;

            return false;
        }

        private bool IsValidTarget(Transform target)
        {
            if(target == null) return false;

            if(target.TryGetComponent(out HealthController health) && health.IsDead)
                return false;

            if(Vector3.Distance(transform.position, target.position) > _attackRange)
                return false;

            return true;
        }

        private void TryAttack()
        {
            float attackSpeed = _stats.AttackSpeed.Value;
            float cooldown    = attackSpeed > 0 ? 1f / attackSpeed : 1f;

            if(!(Time.time >= _lastAttackTime + cooldown))
                return;

            Fire();
            _lastAttackTime = Time.time;
        }

        private void Fire()
        {
            if(nexusData.ProjectilePrefab == null || _currentTarget == null) return;

            var targetCollider = _currentTarget.GetComponent<Collider>()
                                 ?? _currentTarget.GetComponentInChildren<Collider>()
                                 ?? _currentTarget.GetComponentInParent<Collider>();

            var targetCenter = targetCollider != null
                ? targetCollider.bounds.center
                : _currentTarget.position + (Vector3.up * 1.0f);

            var fireDirection      = (targetCenter - firePoint.position).normalized;
            var projectileRotation = Quaternion.LookRotation(fireDirection);

            float absoluteDamage = _stats.Damage.Value;

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtimeView.realtime
                          };

            var projectileObj = Realtime.Instantiate("Projectile/" + nexusData.ProjectilePrefab.name, firePoint.position, projectileRotation, options);
            var projectile    = projectileObj.GetComponent<BaseProjectile>();

            var targetHealth = _currentTarget.GetComponentInParent<HealthController>();
            int targetId     = targetHealth?.EntityID ?? 0;

            if(projectile is HomingProjectile homingProj && targetId != 0)
                homingProj.InitializeHoming(_broadcaster, _vfxManager, fireDirection, absoluteDamage, targetId);
            else
                projectile.Initialize(_broadcaster, _vfxManager, fireDirection, absoluteDamage);
        }

        private void HandleGlobalDamage(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType)
        {
            if(!_realtimeView.isOwnedLocallySelf || _health.IsDead) return;

            if(_isAggroLockedOnPlayer && IsValidTarget(_currentTarget)) return;

            var attacker = EntityRegistry.GetTransform(attackerID);
            var victim   = EntityRegistry.GetTransform(targetID);

            if(attacker == null || victim == null) return;

            bool isVictimAlly    = !IsEnemy(victim) && victim.GetComponentInParent<ITeamable>()?.Team == Team;
            bool isAttackerEnemy = IsEnemy(attacker);

            if(isVictimAlly && isAttackerEnemy)
            {
                bool isVictimPlayer   = victim.gameObject.layer == _playerLayer;
                bool isAttackerPlayer = attacker.gameObject.layer == _playerLayer;

                if(isVictimPlayer && isAttackerPlayer)
                {
                    float dist = Vector3.Distance(transform.position, attacker.position);
                    if(dist <= _attackRange)
                    {
                        _currentTarget         = attacker;
                        _isAggroLockedOnPlayer = true;
                        _lastAttackTime        = 0f; // Anında tepki ver
                    }
                }
            }
        }

        private void HandleNexusDeath()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            Debug.Log($"<color=red>[GAME OVER]</color> {Team} takımının Nexus'u yıkıldı!");

            if(_vfxManager != null)
                _vfxManager.BroadcastVfx(VfxType.Destroy_Tower, transform.position, Quaternion.identity);

            // Nexus yok oluş sürecini asenkron yönetelim
            ProcessGameOverAsync(_destroyCts.Token).Forget();
        }

        private async UniTaskVoid ProcessGameOverAsync(CancellationToken token)
        {
            // Patlama efektinin oynanması ve UI bildirimi için kısa bir gecikme
            await UniTask.Delay(1500, cancellationToken: token);

            // Rakip takım kazandı
            var winningTeam = Team == Team.Blue ? Team.Red : Team.Blue;

            // MatchManager üzerinden oyunu bitiriyoruz (Otorite tetikler, tüm istemcilere State değişikliği gider)
            _matchManager.EndGameNetworked(winningTeam);

            // Otorite bizde olduğu için ağdaki objeyi siliyoruz.
            Realtime.Destroy(gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(transform.position, nexusData != null ? nexusData.AttackRange : 15f);
        }
    }
}
