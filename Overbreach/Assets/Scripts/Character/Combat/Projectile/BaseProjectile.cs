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
        [SerializeField] protected float lifeTime         = 3f;
        [SerializeField] protected float damageMultiplier = 1.0f;

        [Header("VFX Settings")]
        [SerializeField] protected VfxType hitVfxType = VfxType.None;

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
                Rb.linearVelocity = direction * speed;
                Invoke(nameof(NetworkDestroy), lifeTime);
            }
        }

        protected virtual void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;
            if(HasHit) return;

            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            Team myTeam     = GetEntityTeam(OwnerBroadcaster.transform);
            Team targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            HealthController targetHealth = other.GetComponentInParent<HealthController>();

            bool isDamageable = targetHealth != null && targetHealth.EntityID != 0;

            if(isDamageable)
                ApplyDamage(targetHealth);

            if(isDamageable || !other.isTrigger)
            {
                HasHit = true;
                PlayHitVfx();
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
                                  DamageType     = 0,
                                  IsCritical     = false
                              }
                          };

            OwnerBroadcaster.BroadcastHits(hitList);
        }

        protected virtual void PlayHitVfx()
        {
            if(VfxManager == null || hitVfxType == VfxType.None) return;

            VfxManager.BroadcastVfx(hitVfxType, transform.position, Quaternion.identity);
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
