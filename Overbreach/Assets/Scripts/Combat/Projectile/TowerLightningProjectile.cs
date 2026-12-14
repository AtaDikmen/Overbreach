using System.Collections.Generic;
using Character;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using TowerSystem;
using UnityEngine;

namespace Combat.Projectile
{
    public class TowerLightningProjectile : HomingProjectile
    {
        [Header("Chain Lightning Settings")]
        [SerializeField] private int maxBounces = 3;
        [SerializeField] private float     bounceRadius = 6.0f;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private float     timeBetweenBounces = 0.1f;
        [Range(0f, 1f)]
        [SerializeField] private float damageFalloff = 1.0f;

        private          Collider[]   _hitColliders;
        private readonly HashSet<int> _damagedEntities = new HashSet<int>();

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf || HasHit || !CheckOwner()) return;

            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster.transform);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            var targetHealth = other.GetComponentInParent<HealthController>();

            if(other.isTrigger && targetHealth == null) return;

            if(targetHealth != null && targetHealth.EntityID != 0 && !targetHealth.IsDead)
            {
                HasHit = true;
                CancelInvoke(nameof(NetworkDestroy)); // Chain owns the remaining lifetime.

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

            float currentDamage = FinalDamage;
            var   currentPos    = initialCollider.bounds.center;
            var   initialHealth = initialCollider.GetComponentInParent<HealthController>();

            if(initialHealth != null)
            {
                HitTarget(initialHealth, currentDamage);
                _damagedEntities.Add(initialHealth.EntityID);
                currentDamage *= damageFalloff;
            }

            for(int i = 0; i < maxBounces; i++)
            {
                await UniTask.Delay(Mathf.RoundToInt(timeBetweenBounces * 1000),
                    cancellationToken: destroyCancellationToken);
                if(!RealtimeView.isOwnedLocallySelf || !CheckOwner()) return;

                var nextTarget = FindNextTarget(currentPos, myTeam, out Vector3 nextPos);

                if(nextTarget == null) break;

                VfxManager?.BroadcastTeslaArc(currentPos, nextPos, i);
                HitTarget(nextTarget, currentDamage);
                _damagedEntities.Add(nextTarget.EntityID);

                currentDamage *= damageFalloff;
                currentPos    =  nextPos;
            }

            NetworkDestroy();
        }

        private void HitTarget(HealthController targetHealth, float damage)
        {
            if(OwnerBroadcaster == null) return;

            PlayAttachedStatusVfx(targetHealth.EntityID);

            OwnerBroadcaster.BroadcastHit(new CombatHitData
                                          {
                                              TargetEntityID = targetHealth.EntityID,
                                              Damage         = damage,
                                              DamageType     = damageType,
                                              IsCritical     = false
                                          });
        }

        private HealthController FindNextTarget(Vector3 searchCenter, Team myTeam, out Vector3 targetPos)
        {
            targetPos = searchCenter;
            HealthController bestTarget  = null;
            float            closestDist = float.MaxValue;

            int hitCount = TowerOverlap.Query(searchCenter, bounceRadius, enemyLayer, ref _hitColliders);

            for(int i = 0; i < hitCount; i++)
            {
                var hitCol = _hitColliders[i];
                if(OwnerBroadcaster != null && hitCol.gameObject == OwnerBroadcaster.gameObject) continue;

                var health = hitCol.GetComponentInParent<HealthController>();
                if(health == null || health.EntityID == 0 || health.IsDead) continue;

                if(_damagedEntities.Contains(health.EntityID)) continue;

                var targetTeam = GetEntityTeam(hitCol.transform);
                if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam) continue;

                var   center = hitCol.bounds.center;
                float dist   = (searchCenter - center).sqrMagnitude;
                if(dist < closestDist)
                {
                    closestDist = dist;
                    bestTarget  = health;
                    targetPos   = center;
                }
            }
            return bestTarget;
        }
    }
}
