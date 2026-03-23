using System.Collections.Generic;
using Classes;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEngine;
using VFX;

namespace Character.Combat.Projectile
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    public abstract class BaseProjectile : MonoBehaviour
    {
        [Header("Base Settings")]
        [SerializeField] protected float speed = 20f;
        [SerializeField] protected float lifeTime         = 5f;
        [SerializeField] protected float damageMultiplier = 1.0f;

        [Header("VFX Settings")]
        [Tooltip("Mermi YARATILDIĞINDA (fırlatılırken) çıkış noktasında oynayacak efekt.")]
        [SerializeField] protected VfxType castVfxType = VfxType.None;

        [Tooltip("Mermi bir şeye çarptığında O NOKTADA oluşacak serbest patlama efekti.")]
        [SerializeField] protected VfxType impactVfxType = VfxType.None;

        [Tooltip("Mermi bir karaktere hasar verdiğinde O KARAKTERE YAPIŞACAK durum efekti (Yanma, Elektrik vs.)")]
        [SerializeField] protected VfxType attachedStatusVfxType = VfxType.None;

        [SerializeField] protected DamageType damageType = DamageType.Default;

        protected CombatBroadcaster OwnerBroadcaster;
        protected NetworkVfxManager VfxManager;

        protected Rigidbody    Rb;
        protected RealtimeView RealtimeView;
        protected bool         HasHit;

        protected virtual void Awake()
        {
            Rb           = GetComponent<Rigidbody>();
            RealtimeView = GetComponent<RealtimeView>();
        }

        /// <summary>
        /// Mermi yaratıldıktan hemen sonra bu fonksiyon çağırılmalı.
        /// </summary>
        public void Initialize(CombatBroadcaster owner, NetworkVfxManager vfxManager, Vector3 direction)
        {
            OwnerBroadcaster = owner;
            VfxManager       = vfxManager;

            if(RealtimeView.isOwnedLocallySelf)
            {
                PlayCastVfx();

                Rb.linearVelocity = direction * speed;
                Invoke(nameof(NetworkDestroy), lifeTime);
            }
        }

        protected virtual void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;
            if(HasHit) return;

            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster.transform);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            HealthController targetHealth = other.GetComponentInParent<HealthController>();

            bool isDamageable = targetHealth != null && targetHealth.EntityID != 0;

            if(isDamageable)
            {
                ApplyDamage(targetHealth);
                // Hasar alan karaktere yapışan efekti gönder (Eğer tanımlanmışsa)
                PlayAttachedStatusVfx(targetHealth.EntityID);
            }

            if(isDamageable || !other.isTrigger)
            {
                HasHit = true;
                PlayImpactVfx(transform.position);
                NetworkDestroy();
            }
        }

        private void ApplyDamage(HealthController targetHealth)
        {
            var   stats    = OwnerBroadcaster.GetComponent<StatsController>();
            float baseDmg  = stats != null ? stats.Damage.Value : 10f;
            float finalDmg = baseDmg * damageMultiplier;

            var hitList = new List<CombatHitData>
                          {
                              new CombatHitData
                              {
                                  TargetEntityID = targetHealth.EntityID,
                                  Damage         = finalDmg,
                                  DamageType     = damageType,
                                  IsCritical     = false
                              }
                          };

            OwnerBroadcaster.BroadcastHits(hitList);
        }

        protected void PlayCastVfx()
        {
            if(VfxManager == null || castVfxType == VfxType.None) return;

            // Merminin çıkış rotasyonunu ve pozisyonunu kullanarak Cast efektini yarat
            VfxManager.BroadcastVfx(castVfxType, transform.position, transform.rotation, 0);
        }

        protected void PlayImpactVfx(Vector3 position)
        {
            if(VfxManager == null || impactVfxType == VfxType.None) return;

            VfxManager.BroadcastVfx(impactVfxType, position, Quaternion.identity, 0);
        }

        protected void PlayAttachedStatusVfx(int entityId)
        {
            if(VfxManager == null || attachedStatusVfxType == VfxType.None || entityId == 0) return;

            VfxManager.BroadcastVfx(attachedStatusVfxType, Vector3.zero, Quaternion.identity, entityId);
        }

        protected Team GetEntityTeam(Transform entityTransform)
        {
            if(entityTransform == null) return Team.Neutral;

            var teamableEntity = entityTransform.GetComponentInParent<ITeamable>();

            return teamableEntity?.Team ?? Team.Neutral;
        }

        protected void NetworkDestroy()
        {
            if(RealtimeView.isOwnedLocallySelf)
                Realtime.Destroy(gameObject);
        }
    }
}
