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
            // BaseProjectile'ın normal yön/hız atamalarını ve Cast VFX işlemlerini başlat
            base.Initialize(owner, vfxManager, direction, absoluteDamage);

            TargetEntityID  = targetEntityID;
            TargetTransform = EntityRegistry.GetTransform(targetEntityID);

            if(TargetTransform != null)
            {
                TargetHealth   = TargetTransform.GetComponentInParent<HealthController>();
                TargetCollider = TargetTransform.GetComponent<Collider>() 
                                 ?? TargetTransform.GetComponentInChildren<Collider>();
            }
        }

        protected virtual void FixedUpdate()
        {
            if(!RealtimeView.isOwnedLocallySelf || HasHit) return;

            // Hedef mevcutsa ve ölmemişse takip et. 
            // Eğer ölürse blok çalışmaz, mermi mevcut "Rb.linearVelocity" vektörüyle düz uçmaya devam eder.
            if(TargetTransform != null && TargetHealth is { IsDead: false })
            {
                Vector3 targetPos = TargetCollider != null 
                    ? TargetCollider.bounds.center 
                    : TargetTransform.position + (Vector3.up * 1f);

                Vector3 direction       = (targetPos - transform.position).normalized;
                Vector3 desiredVelocity = direction * speed;

                // GC üretmeden, yumuşak ve kavisli bir dönüş (Slerp yerine Lerp fizik motoru için daha ucuzdur)
                Rb.linearVelocity = Vector3.Lerp(Rb.linearVelocity, desiredVelocity, Time.fixedDeltaTime * turnSpeed);
                
                if(Rb.linearVelocity.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(Rb.linearVelocity);
            }
        }
    }
}