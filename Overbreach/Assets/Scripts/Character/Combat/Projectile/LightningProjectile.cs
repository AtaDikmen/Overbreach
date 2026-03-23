using System.Collections.Generic;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using Stats;
using UnityEngine;

namespace Character.Combat.Projectile
{
    public class LightningProjectile : BaseProjectile
    {
        [Header("Chain Lightning Settings")]
        [SerializeField] private int maxBounces = 3;
        [SerializeField] private float     bounceRadius = 6.0f;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private float     timeBetweenBounces = 0.1f;
        [Range(0f, 1f)]
        [SerializeField] private float damageFalloff = 1.0f;

        private readonly Collider[]   _hitColliders    = new Collider[20];
        private readonly HashSet<int> _damagedEntities = new HashSet<int>();

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;
            if(HasHit) return;

            if(OwnerBroadcaster != null && other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster != null ? OwnerBroadcaster.transform : null);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            var targetHealth = other.GetComponentInParent<HealthController>();

            if(other.isTrigger && targetHealth == null) return;

            if(targetHealth != null && targetHealth.EntityID != 0 && !targetHealth.IsDead)
            {
                HasHit = true;

                Rb.linearVelocity = Vector3.zero;
                Rb.isKinematic    = true;

                var col                     = GetComponent<Collider>();
                if(col != null) col.enabled = false;

                PlayImpactVfx(transform.position);

                ProcessChainLightningAsync(myTeam, other).Forget();
            }
            else if(!other.isTrigger)
            {
                HasHit = true;
                PlayImpactVfx(transform.position);
                NetworkDestroy();
            }
        }

        private async UniTaskVoid ProcessChainLightningAsync(Team myTeam, Collider initialCollider)
        {
            _damagedEntities.Clear();

            var   stats             = OwnerBroadcaster.GetComponent<StatsController>();
            float baseDmg           = stats != null ? stats.Damage.Value : 10f;
            float currentMultiplier = damageMultiplier;

            var currentPos    = initialCollider.bounds.center;
            var initialHealth = initialCollider.GetComponentInParent<HealthController>();

            if(initialHealth != null)
            {
                HitTarget(initialHealth, currentPos, baseDmg * currentMultiplier);
                _damagedEntities.Add(initialHealth.EntityID);
                currentMultiplier *= damageFalloff;
            }

            for(int i = 0; i < maxBounces; i++)
            {
                await UniTask.Delay(Mathf.RoundToInt(timeBetweenBounces * 1000));

                var nextTarget = FindNextTarget(currentPos, myTeam, out Vector3 nextPos);

                if(nextTarget == null) break;

                HitTarget(nextTarget, nextPos, baseDmg * currentMultiplier);
                _damagedEntities.Add(nextTarget.EntityID);
                currentMultiplier *= damageFalloff;
                currentPos        =  nextPos;
            }

            NetworkDestroy();
        }

        private void HitTarget(HealthController targetHealth, Vector3 targetCenter, float damage)
        {
            if(OwnerBroadcaster == null) return;

            PlayAttachedStatusVfx(targetHealth.EntityID);

            var hitList = new List<CombatHitData>
                          {
                              new CombatHitData
                              {
                                  TargetEntityID = targetHealth.EntityID,
                                  Damage         = damage,
                                  DamageType     = damageType,
                                  IsCritical     = false
                              }
                          };

            OwnerBroadcaster.BroadcastHits(hitList);
        }

        private HealthController FindNextTarget(Vector3 searchCenter, Team myTeam, out Vector3 targetPos)
        {
            targetPos = searchCenter;
            HealthController bestTarget  = null;
            float            closestDist = float.MaxValue;

            int hitCount = Physics.OverlapSphereNonAlloc(searchCenter, bounceRadius, _hitColliders, enemyLayer);

            for(int i = 0; i < hitCount; i++)
            {
                var hitCol = _hitColliders[i];
                if(OwnerBroadcaster != null && hitCol.gameObject == OwnerBroadcaster.gameObject) continue;

                var health = hitCol.GetComponentInParent<HealthController>();
                if(health == null || health.EntityID == 0 || health.IsDead) continue;

                if(_damagedEntities.Contains(health.EntityID)) continue;

                var targetTeam = GetEntityTeam(hitCol.transform);
                if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam) continue;

                float dist = Vector3.Distance(searchCenter, hitCol.bounds.center);
                if(dist < closestDist)
                {
                    closestDist = dist;
                    bestTarget  = health;
                    targetPos   = hitCol.bounds.center;
                }
            }
            return bestTarget;
        }
    }
}
