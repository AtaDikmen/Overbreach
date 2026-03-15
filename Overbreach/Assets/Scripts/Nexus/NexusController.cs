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
using Core.Data;

namespace Nexus
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(StatsController))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    [RequireComponent(typeof(NetworkDependencyInjector))]
    public class NexusController : MonoBehaviour, ITeamable
    {
        [Header("Data")]
        [SerializeField] private TowerData nexusData;
        [SerializeField] private Transform firePoint;

        [Header("Visuals")]
        [SerializeField] private MeshRenderer crystalRenderer;
        [SerializeField] private Material blueTeamMaterial;
        [SerializeField] private Material redTeamMaterial;

        [Header("Settings")]
        [SerializeField] private LayerMask enemyLayer;

        // --- Dependencies ---
        private StatsController   _stats;
        private HealthController  _health;
        private CombatBroadcaster _broadcaster;
        private RealtimeView      _realtimeView;
        private NetworkVfxManager _vfxManager;
        private GameManager       _gameManager; // Oyun sonu tetiklemesi için

        // --- State ---
        private Transform _currentTarget;
        private float     _lastAttackTime;
        private float     _attackRange;

        // --- Optimizations ---
        private          float                   _targetScanTimer;
        private const    float                   TargetScanInterval = 0.25f;
        private readonly Collider[]              _hitResults        = new Collider[20]; // GC Allocation engellemek için önbelleklenmiş dizi
        private          CancellationTokenSource _destroyCts;

        public Team Team { get; private set; }

        [Inject]
        public void Construct(NetworkVfxManager vfxManager, GameManager gameManager)
        {
            _vfxManager  = vfxManager;
            _gameManager = gameManager;
        }

        private void Awake()
        {
            _stats        = GetComponent<StatsController>();
            _health       = GetComponent<HealthController>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        private void OnEnable()
        {
            if(_health != null)
                _health.OnDeath.AddListener(HandleNexusDeath);

            _destroyCts = new CancellationTokenSource();
        }

        private void OnDisable()
        {
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleNexusDeath);

            _destroyCts?.Cancel();
            _destroyCts?.Dispose();
        }

        public void InitializeNexus(Team team)
        {
            Team = team;

            if(nexusData != null)
            {
                _stats.InitializeFromTower(nexusData);
                _health.Initialize();
                _attackRange = nexusData.AttackRange;
            }

            SetTeamColor(team);
        }

        private void SetTeamColor(Team team)
        {
            if(crystalRenderer == null) return;

            crystalRenderer.material = team switch
                                       {
                                           Team.Blue => blueTeamMaterial,
                                           Team.Red  => redTeamMaterial,
                                           _         => crystalRenderer.material
                                       };
        }

        private void Update()
        {
            // Yapay zeka hesaplamaları sadece otoriteye sahip istemcide (Master Client) çalışır.
            if(!_realtimeView.isOwnedLocallySelf || _health.IsDead) return;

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
            if(IsValidTarget(_currentTarget)) return;

            _currentTarget = null;

            // Allocation yapmayan performanslı OverlapSphere kullanımı
            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _attackRange, _hitResults, enemyLayer);

            float     closestDist = Mathf.Infinity;
            Transform bestTarget  = null;

            for(int i = 0; i < hitCount; i++)
            {
                var hitCollider = _hitResults[i];
                if(hitCollider.transform == transform) continue;

                var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                if(targetHealth != null && !targetHealth.IsDead)
                {
                    if(IsEnemy(hitCollider.transform))
                    {
                        float dist = Vector3.Distance(transform.position, hitCollider.transform.position);
                        if(dist < closestDist)
                        {
                            closestDist = dist;
                            bestTarget  = hitCollider.transform;
                        }
                    }
                }
            }

            _currentTarget = bestTarget;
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

            Vector3 targetCenter = _currentTarget.position;

            var targetCollider = _currentTarget.GetComponent<Collider>()
                                 ?? _currentTarget.GetComponentInChildren<Collider>()
                                 ?? _currentTarget.GetComponentInParent<Collider>();

            if(targetCollider != null)
                targetCenter = targetCollider.bounds.center;
            else
                targetCenter += Vector3.up * 1.0f;

            Vector3    fireDirection      = (targetCenter - firePoint.position).normalized;
            Quaternion projectileRotation = Quaternion.LookRotation(fireDirection);

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtimeView.realtime
                          };

            var projectileObj = Realtime.Instantiate("Projectile/" + nexusData.ProjectilePrefab.name, firePoint.position, projectileRotation, options);

            var projectile = projectileObj.GetComponent<BaseProjectile>();
            projectile.Initialize(_broadcaster, _vfxManager, fireDirection);
        }

        private void HandleNexusDeath()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            Debug.Log($"<color=red>[GAME OVER]</color> {Team} takımının Nexus'u yıkıldı!");

            if(_vfxManager != null)
                _vfxManager.BroadcastVfx(VfxType.Tower_Explosion, transform.position, Quaternion.identity);

            // Nexus yok oluş sürecini asenkron yönetelim
            ProcessGameOverAsync(_destroyCts.Token).Forget();
        }

        private async UniTaskVoid ProcessGameOverAsync(CancellationToken token)
        {
            // Patlama efektinin oynanması ve UI bildirimi için kısa bir gecikme (GC yaratmaz)
            await UniTask.Delay(1500, cancellationToken: token);

            // Rakip takım kazandı
            Team winningTeam = Team == Team.Blue ? Team.Red : Team.Blue;

            // Eğer GameManager'a bir Win/Lose event'i eklersek buradan tetikleyebiliriz.
            // _gameManager.EndGameNetworked(winningTeam);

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
