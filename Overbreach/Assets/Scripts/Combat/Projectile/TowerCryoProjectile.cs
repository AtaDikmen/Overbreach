using System.Collections.Generic;
using Character;
using Classes;
using Enums;
using TowerSystem;
using UnityEngine;

namespace Combat.Projectile
{
    public class TowerCryoProjectile : HomingProjectile
    {
        [Header("Cryo AoE Settings")]
        [SerializeField] private float explosionRadius = 3.5f;
        [SerializeField] private LayerMask enemyLayer;

        private readonly HashSet<int> _hitEntities = new HashSet<int>();
        private          Collider[]   _hitColliders;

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

            HasHit            = true;
            Rb.linearVelocity = Vector3.zero;
            Rb.isKinematic    = true;

            var col                     = GetComponent<Collider>();
            if(col != null) col.enabled = false;

            PlayImpactVfx(transform.position);

            ApplyCryoExplosion(myTeam, targetHealth);

            NetworkDestroy();
        }

        private void ApplyCryoExplosion(Team myTeam, HealthController primaryTarget)
        {
            if(primaryTarget != null && primaryTarget.EntityID != 0 && !primaryTarget.IsDead)
            {
                _hitEntities.Add(primaryTarget.EntityID);
                OwnerBroadcaster.BroadcastHit(new CombatHitData
                                              {
                                                  TargetEntityID = primaryTarget.EntityID,
                                                  Damage         = FinalDamage,
                                                  DamageType     = DamageType.Ice,
                                                  IsCritical     = false
                                              });

                PlayAttachedStatusVfx(primaryTarget.EntityID);
            }

            int hitCount = TowerOverlap.Query(transform.position, explosionRadius, enemyLayer, ref _hitColliders);

            for(int i = 0; i < hitCount; i++)
            {
                var hitCol = _hitColliders[i];
                var health = hitCol.GetComponentInParent<HealthController>();

                if(health == null || health.EntityID == 0 || health.IsDead) continue;
                if(!_hitEntities.Add(health.EntityID)) continue;

                var targetTeam = GetEntityTeam(hitCol.transform);
                if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam) continue;

                OwnerBroadcaster.BroadcastHit(new CombatHitData
                                              {
                                                  TargetEntityID = health.EntityID,
                                                  Damage         = 0f,
                                                  DamageType     = DamageType.Ice,
                                                  IsCritical     = false
                                              });

                PlayAttachedStatusVfx(health.EntityID);
            }
        }
    }
}
