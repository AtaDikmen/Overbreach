using System.Collections.Generic;
using Classes;
using Enums;
using Stats;
using UnityEngine;

namespace Character.Combat.Projectile
{
    public class RicochetArrowProjectile : BaseProjectile
    {
        public override float WorldRadius => 0.17f;

        [Header("Ricochet Settings")]
        [SerializeField] private int maxBounces = 3;
        [SerializeField] private float     bounceRadius = 10.0f;
        [SerializeField] private LayerMask enemyLayer;
        [Range(0f, 1f)]
        [SerializeField] private float damageFalloff = 1.0f;

        private          int        _currentBounces = 0;
        private readonly Collider[] _hitColliders   = new Collider[20];

        private int _lastHitEntityID = 0;

        public void ApplyPerks(ArcherCombat archer)
        {
            maxBounces    += archer.BonusBounces;
            bounceRadius  += archer.BounceReach;
            damageFalloff =  Mathf.Clamp01(damageFalloff + archer.RetentionBonus);
        }

        private void Update()
        {
            if(Rb != null && Rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(Rb.linearVelocity);
        }

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf || HasHit || !CheckOwner() || IgnoreContact(other)) return;

            if(OwnerBroadcaster != null && other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster != null ? OwnerBroadcaster.transform : null);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            var targetHealth = other.GetComponentInParent<HealthController>();

            if(targetHealth == null && !other.isTrigger)
            {
                HasHit = true;
                PlayImpactVfx(transform.position);
                NetworkDestroy();
                return;
            }

            if(targetHealth != null && targetHealth.EntityID != 0 && !targetHealth.IsDead)
            {
                if(targetHealth.EntityID == _lastHitEntityID) return;

                ApplyRicochetDamage(targetHealth);

                _lastHitEntityID = targetHealth.EntityID;
                PlayImpactVfx(transform.position);

                if(_currentBounces < maxBounces)
                {
                    var nextTarget = FindNextTarget(transform.position, myTeam, out Vector3 nextPos);

                    if(nextTarget != null)
                    {
                        _currentBounces++;

                        var newDirection = (nextPos - transform.position).normalized;

                        Rb.linearVelocity = Vector3.zero;
                        Rb.linearVelocity = newDirection * speed;
                        return;
                    }
                }

                HasHit = true;
                NetworkDestroy();
            }
        }

        private void ApplyRicochetDamage(HealthController targetHealth)
        {
            if(OwnerBroadcaster == null) return;

            PlayAttachedStatusVfx(targetHealth.EntityID);

            float currentHitDamage = FinalDamage * Mathf.Pow(damageFalloff, _currentBounces);

            var hitList = new List<CombatHitData>
                          {
                              new CombatHitData
                              {
                                  TargetEntityID = targetHealth.EntityID,
                                  Damage         = currentHitDamage,
                                  DamageType     = DamageType.Default,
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

                // En önemli koşul: Kendi kendine (son vurulan kişiye) sekemez!
                // Başka hedefler arar.
                if(health.EntityID == _lastHitEntityID) continue;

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
