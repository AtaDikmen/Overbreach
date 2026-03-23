using System.Collections.Generic;
using Classes;
using Enums;
using Stats;
using UnityEngine;

namespace Character.Combat.Projectile
{
    public class UltimateArrowProjectile : BaseProjectile
    {
        private readonly HashSet<int> _damagedEntities = new HashSet<int>();

        private void Update()
        {
            if(Rb != null && Rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(Rb.linearVelocity);
        }

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;

            if(OwnerBroadcaster != null && other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster != null ? OwnerBroadcaster.transform : null);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            var targetHealth = other.GetComponentInParent<HealthController>();

            if(targetHealth != null && targetHealth.EntityID != 0 && !targetHealth.IsDead)
            {
                if(_damagedEntities.Contains(targetHealth.EntityID)) return;

                ApplyPiercingDamage(targetHealth);
                _damagedEntities.Add(targetHealth.EntityID);

                PlayImpactVfx(transform.position);
            }
        }

        private void ApplyPiercingDamage(HealthController targetHealth)
        {
            if(OwnerBroadcaster == null) return;

            // Hedefe yapışan bir durum efekti (Örn: Zırh kırılma efekti) varsa oynat
            PlayAttachedStatusVfx(targetHealth.EntityID);

            var   stats   = OwnerBroadcaster.GetComponent<StatsController>();
            float baseDmg = stats != null ? stats.Damage.Value : 10f;

            // Ultimate olduğu için base damage üzerinden multiplier uygulanır
            float finalDamage = baseDmg * damageMultiplier;

            var hitList = new List<CombatHitData>
                          {
                              new CombatHitData
                              {
                                  TargetEntityID = targetHealth.EntityID,
                                  Damage         = finalDamage,
                                  DamageType     = DamageType.TrueDamage,
                                  IsCritical     = false
                              }
                          };

            OwnerBroadcaster.BroadcastHits(hitList);
        }
    }
}
