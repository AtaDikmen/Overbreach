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

        private readonly RaycastHit[]    _contacts = new RaycastHit[32];
        private          CapsuleCollider _capsule;
        private          int             _layers;

        protected override void Awake()
        {
            base.Awake();
            _capsule = GetComponent<CapsuleCollider>();
            for(int layer = 0; layer < 32; layer++)
                if(!Physics.GetIgnoreLayerCollision(gameObject.layer, layer))
                    _layers |= 1 << layer;
        }

        private void FixedUpdate()
        {
            if(!RealtimeView.isOwnedLocallySelf || HasHit || !CheckOwner() || _capsule == null) return;
            Vector3 step = Rb.linearVelocity * Time.fixedDeltaTime;
            if(step.sqrMagnitude < 0.000001f) return;

            // Sweep the Z-axis capsule over this physics step, nearest contacts first.
            Vector3 center = transform.TransformPoint(_capsule.center);
            float   radius = _capsule.radius;
            Vector3 extent = transform.forward * Mathf.Max(0, _capsule.height * 0.5f - radius);
            int count = Physics.CapsuleCastNonAlloc(center - extent, center + extent, radius,
                step.normalized, _contacts, step.magnitude, _layers, QueryTriggerInteraction.Collide);
            for(int i = 0; i < count && !HasHit; i++)
            {
                int nearest = i;
                for(int j = i + 1; j < count; j++)
                    if(_contacts[j].distance < _contacts[nearest].distance)
                        nearest = j;
                var hit = _contacts[nearest];
                _contacts[nearest] = _contacts[i];
                if(hit.collider != null && hit.collider.attachedRigidbody != Rb &&
                   !Physics.GetIgnoreCollision(_capsule, hit.collider))
                    ResolveContact(hit.collider, hit.point);
            }
        }

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf || HasHit || !CheckOwner()) return;
            ResolveContact(other, transform.position);
        }

        private void ResolveContact(Collider other, Vector3 point)
        {
            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster.transform);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            var targetHealth = other.GetComponentInParent<HealthController>();

            if(targetHealth != null && targetHealth.EntityID != 0)
            {
                if(!targetHealth.IsDead && _hitEntities.Add(targetHealth.EntityID))
                {
                    ApplyPiercingDamage(targetHealth);
                    PlayAttachedStatusVfx(targetHealth.EntityID);

                    // Mermi hedefin içinden geçerken ufak bir kan/kıvılcım efekti oynat
                    PlayImpactVfx(point);
                }
            }
            // Hasar alabilen bir obje değilse ve Trigger bir alan da değilse (Duvar, Zemin, Engel vs.)
            else if(!other.isTrigger)
            {
                HasHit = true;
                PlayImpactVfx(point);
                NetworkDestroy();
            }
        }

        private void ApplyPiercingDamage(HealthController targetHealth)
        {
            if(OwnerBroadcaster == null) return;

            OwnerBroadcaster.BroadcastHit(new CombatHitData
                                          {
                                              TargetEntityID = targetHealth.EntityID,
                                              Damage         = FinalDamage,
                                              DamageType     = damageType,
                                              IsCritical     = false
                                          });
        }
    }
}
