using System.Collections.Generic;
using Classes;
using Enums;
using UnityEngine;

namespace Character.Combat.Projectile
{
    public class WarriorSlashProjectile : BaseProjectile
    {
        public override float WorldRadius => 0.18f;

        private readonly HashSet<int> _hitEntities = new HashSet<int>();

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

            HealthController targetHealth = other.GetComponentInParent<HealthController>();

            if(targetHealth != null && targetHealth.EntityID != 0 && !targetHealth.IsDead)
            {
                if(!_hitEntities.Add(targetHealth.EntityID)) return;

                ApplyPiercingDamage(targetHealth);

                PlayImpactVfx(other.ClosestPoint(transform.position));
            }
        }

        private void ApplyPiercingDamage(HealthController targetHealth)
        {
            if(OwnerBroadcaster == null) return;

            PlayAttachedStatusVfx(targetHealth.EntityID);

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
