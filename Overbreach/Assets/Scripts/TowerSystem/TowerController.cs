using Character;
using Character.Combat;
using Character.Combat.Projectile;
using Character.Network;
using Core.Data;
using Enums;
using Normal.Realtime;
using Stats;
using UnityEngine;
using VContainer;
using VFX;

namespace TowerSystem
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(StatsController))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(CombatBroadcaster))]
    public class TowerController : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private TowerData towerData;
        [SerializeField] private Transform turretHead; // Dönecek olan kafa kısmı
        [SerializeField] private Transform firePoint;  // Merminin çıkacağı uç

        [Header("Settings")]
        [SerializeField] private LayerMask enemyLayer; // Player ve Minion layerları

        // --- Dependencies ---
        private StatsController   _stats;
        private HealthController  _health;
        private CombatBroadcaster _broadcaster;
        private RealtimeView      _realtimeView;
        private NetworkVfxManager _vfxManager;

        // --- State ---
        private Team      _myTeam;
        private Transform _currentTarget;
        private float     _lastAttackTime;
        private float     _attackRange;

        [Inject]
        public void Construct(NetworkVfxManager vfxManager)
        {
            _vfxManager = vfxManager;
        }

        private void Awake()
        {
            _stats        = GetComponent<StatsController>();
            _health       = GetComponent<HealthController>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        // TowerSocket tarafından çağrılacak başlatma fonksiyonu
        public void InitializeTower(Team team)
        {
            _myTeam = team;

            if(towerData != null)
            {
                _stats.InitializeFromTower(towerData);
                _health.Initialize();
                _attackRange = towerData.AttackRange;
            }

            // SetTeamColor(team); 
        }

        private void Update()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_health.IsDead) return;

            FindTarget();

            if(_currentTarget != null)
            {
                RotateTowardsTarget();
                TryAttack();
            }
        }

        private void FindTarget()
        {
            if(IsValidTarget(_currentTarget)) return;

            _currentTarget = null;

            Collider[] hits = Physics.OverlapSphere(transform.position, _attackRange, enemyLayer);

            float     closestDist = Mathf.Infinity;
            Transform bestTarget  = null;

            foreach(var hit in hits)
            {
                if(hit.transform == transform) continue;

                if(hit.TryGetComponent(out HealthController targetHealth))
                {
                    if(targetHealth.IsDead) continue;

                    if(IsEnemy(hit.transform))
                    {
                        float dist = Vector3.Distance(transform.position, hit.transform.position);
                        if(dist < closestDist)
                        {
                            closestDist = dist;
                            bestTarget  = hit.transform;
                        }
                    }
                }
            }

            _currentTarget = bestTarget;
        }

        private bool IsEnemy(Transform target)
        {
            if(target.TryGetComponent(out PlayerNetworkData playerNet))
            {
                return playerNet.Team != _myTeam;
            }

            // Minion ise (Henüz Minion class'ın yoksa burayı açma)
            /*
            if (target.TryGetComponent(out MinionController minion))
            {
                 return minion.Team != _myTeam;
            }
            */

            return false; // Tanımsız obje, saldırma
        }

        private bool IsValidTarget(Transform target)
        {
            if(target == null) return false;

            if(target.TryGetComponent(out HealthController health) && health.IsDead) return false;

            if(Vector3.Distance(transform.position, target.position) > _attackRange) return false;

            return true;
        }

        private void RotateTowardsTarget()
        {
            if(turretHead == null) return;

            Vector3 targetCenter = _currentTarget.position + Vector3.up * 1.05f;

            Vector3 direction = (targetCenter - turretHead.position).normalized;

            if(direction != Vector3.zero)
            {
                Quaternion lookRot = Quaternion.LookRotation(direction);
                turretHead.rotation = Quaternion.Slerp(turretHead.rotation, lookRot, Time.deltaTime * 8f);
            }
        }

        private void TryAttack()
        {
            float attackSpeed = _stats.AttackSpeed.Value;
            float cooldown    = attackSpeed > 0 ? 1f / attackSpeed : 1f;

            if(Time.time >= _lastAttackTime + cooldown)
            {
                Fire();
                _lastAttackTime = Time.time;
            }
        }

        private void Fire()
        {
            if(towerData.ProjectilePrefab == null) return;

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtimeView.realtime
                          };

            GameObject projectileObj = Realtime.Instantiate(
                towerData.ProjectilePrefab.name,
                firePoint.position,
                firePoint.rotation,
                options
            );

            var projectile = projectileObj.GetComponent<BaseProjectile>();
            projectile.Initialize(_broadcaster, _vfxManager, firePoint.forward);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, towerData != null ? towerData.AttackRange : 10f);
        }
    }
}
