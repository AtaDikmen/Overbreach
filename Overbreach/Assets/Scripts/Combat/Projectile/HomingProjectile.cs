using Character;
using Character.Combat;
using Character.Combat.Projectile;
using Core.Managers;
using UnityEngine;
using VFX;

namespace Combat.Projectile
{
    public abstract class HomingProjectile : BaseProjectile
    {
        [Header("Homing Settings")]
        [SerializeField] protected float turnSpeed = 15f;

        protected int              TargetEntityID;
        protected Transform        TargetTransform;
        protected HealthController TargetHealth;
        protected Collider         TargetCollider;

        public void InitializeHoming(CombatBroadcaster owner, NetworkVfxManager vfxManager, Vector3 direction, float absoluteDamage, int targetEntityID)
        {
            base.Initialize(owner, vfxManager, direction, absoluteDamage);

            TargetEntityID  = targetEntityID;
            TargetTransform = EntityRegistry.GetTransform(targetEntityID);

            if(TargetTransform != null)
            {
                TargetHealth = TargetTransform.GetComponentInParent<HealthController>();
                TargetCollider = TargetTransform.GetComponent<Collider>()
                                 ?? TargetTransform.GetComponentInChildren<Collider>();
            }
        }

        protected virtual void FixedUpdate()
        {
            if(!RealtimeView.isOwnedLocallySelf || HasHit || !CheckOwner()) return;

            if(TargetTransform == null || TargetHealth == null || !TargetHealth.isActiveAndEnabled ||
               TargetHealth.IsDead || TargetHealth.EntityID != TargetEntityID)
            {
                NetworkDestroy();
                return;
            }

            Vector3 targetPos = TargetCollider != null
                ? TargetCollider.bounds.center
                : TargetTransform.position + (Vector3.up * 1f);

            Vector3 direction       = (targetPos - transform.position).normalized;
            Vector3 desiredVelocity = direction * speed;

            Rb.linearVelocity = Vector3.Lerp(Rb.linearVelocity, desiredVelocity, Time.fixedDeltaTime * turnSpeed);

            if(Rb.linearVelocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(Rb.linearVelocity);
        }
    }
}
