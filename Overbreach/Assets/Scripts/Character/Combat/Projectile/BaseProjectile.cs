using System.Collections.Generic;
using Classes;
using Normal.Realtime;
using Stats;
using UnityEngine;

namespace Character.Combat.Projectile
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    public abstract class BaseProjectile : MonoBehaviour
    {
        [Header("Base Settings")]
        [SerializeField] protected float speed = 20f;
        [SerializeField] protected float      lifeTime         = 3f;
        [SerializeField] protected float      damageMultiplier = 1.0f;
        [SerializeField] protected GameObject hitVfxPrefab;

        public CombatBroadcaster OwnerBroadcaster;

        protected Rigidbody    Rb;
        protected RealtimeView RealtimeView;
        protected bool         HasHit;

        protected virtual void Awake()
        {
            Rb           = GetComponent<Rigidbody>();
            RealtimeView = GetComponent<RealtimeView>();
        }

        protected virtual void Start()
        {
            if(RealtimeView.isOwnedLocallySelf)
            {
                Rb.linearVelocity = transform.forward * speed;
                Invoke(nameof(NetworkDestroy), lifeTime);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;
            if(OwnerBroadcaster == null || HasHit) return;

            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            HealthController targetHealth = other.GetComponent<HealthController>();

            if(targetHealth != null && targetHealth.EntityID != 0)
            {
                HasHit = true;

                var   stats    = OwnerBroadcaster.GetComponent<StatsController>();
                float baseDmg  = stats != null ? stats.Damage.Value : 10f;
                float finalDmg = baseDmg * damageMultiplier;

                var hitList = new List<CombatHitData>
                              {
                                  new CombatHitData
                                  {
                                      TargetEntityID = targetHealth.EntityID,
                                      Damage         = finalDmg,
                                      DamageType     = 0,
                                      IsCritical     = false
                                  }
                              };

                OwnerBroadcaster.BroadcastHits(hitList);

                OnHitVisuals(other);
                NetworkDestroy();
            }
            else if(!other.isTrigger)
            {
                HasHit = true;
                OnHitVisuals(other);
                NetworkDestroy();
            }
        }

        protected virtual void OnHitVisuals(Collider other)
        {
            if(hitVfxPrefab != null)
                Instantiate(hitVfxPrefab, transform.position, Quaternion.identity);
        }

        protected void NetworkDestroy()
        {
            if(RealtimeView.isOwnedLocallySelf)
                Realtime.Destroy(gameObject);
        }
    }
}
