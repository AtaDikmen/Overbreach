using System.Collections.Generic;
using Character;
using Character.Combat.Projectile;
using Classes;
using Enums;
using UnityEngine;

namespace Combat.Projectile
{
    public class TowerHawkProjectile : BaseProjectile
    {
        private readonly HashSet<int> _hitEntities = new HashSet<int>();

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;

            if(OwnerBroadcaster != null && other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster?.transform);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            var targetHealth = other.GetComponentInParent<HealthController>();

            if(targetHealth != null && targetHealth.EntityID != 0)
            {
                if(!targetHealth.IsDead && !_hitEntities.Contains(targetHealth.EntityID))
                {
                    _hitEntities.Add(targetHealth.EntityID);

                    ApplyPiercingDamage(targetHealth);
                    PlayAttachedStatusVfx(targetHealth.EntityID);

                    // Mermi hedefin içinden geçerken ufak bir kan/kıvılcım efekti oynat
                    PlayImpactVfx(transform.position);
                }
            }
            // Hasar alabilen bir obje değilse ve Trigger bir alan da değilse (Duvar, Zemin, Engel vs.)
            else if(!other.isTrigger)
            {
                HasHit = true;
                PlayImpactVfx(transform.position);
                NetworkDestroy();
            }
        }

        private void ApplyPiercingDamage(HealthController targetHealth)
        {
            if(OwnerBroadcaster == null) return;

            var hitList = new List<CombatHitData>
                          {
                              new CombatHitData
                              {
                                  TargetEntityID = targetHealth.EntityID,
                                  Damage         = FinalDamage,
                                  DamageType     = damageType,
                                  IsCritical     = false
                              }
                          };

            OwnerBroadcaster.BroadcastHits(hitList);
        }
    }
}
