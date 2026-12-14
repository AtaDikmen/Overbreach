using Classes;
using Enums;
using Interfaces;
using Normal.Realtime;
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
        [SerializeField] protected float speed = 40f;
        [SerializeField] protected float lifeTime = 2f;

        [Header("VFX Settings")]
        [SerializeField] protected VfxType castVfxType = VfxType.None;
        [SerializeField] protected VfxType impactVfxType         = VfxType.None;
        [SerializeField] protected VfxType attachedStatusVfxType = VfxType.None;

        [SerializeField] protected DamageType damageType = DamageType.Default;

        protected CombatBroadcaster OwnerBroadcaster;
        protected NetworkVfxManager VfxManager;

        protected Rigidbody    Rb;
        protected RealtimeView RealtimeView;
        protected bool         HasHit;

        protected float FinalDamage;
        private   bool  _despawning;

        protected bool CheckOwner()
        {
            if(_despawning) return false;
            if(OwnerBroadcaster != null && OwnerBroadcaster.isActiveAndEnabled) return true;
            NetworkDestroy();
            return false;
        }

        protected virtual void Awake()
        {
            Rb           = GetComponent<Rigidbody>();
            RealtimeView = GetComponent<RealtimeView>();
        }

        /// <summary>
        /// Mermi yaratıldıktan hemen sonra bu fonksiyon çağırılmalı.
        /// absoluteDamage parametresi, oyuncunun perk/level etkileri hesaplanmış NET hasarıdır.
        /// </summary>
        public void Initialize(CombatBroadcaster owner, NetworkVfxManager vfxManager, Vector3 direction, float absoluteDamage)
        {
            OwnerBroadcaster = owner;
            VfxManager       = vfxManager;
            FinalDamage      = absoluteDamage;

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
            if(HasHit || !CheckOwner()) return;

            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster.transform);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            HealthController targetHealth = other.GetComponentInParent<HealthController>();

            if(targetHealth != null && (targetHealth.IsDead || targetHealth.EntityID == 0)) return;
            bool isDamageable = targetHealth != null;

            if(isDamageable)
            {
                ApplyDamage(targetHealth);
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
            OwnerBroadcaster.BroadcastHit(new CombatHitData
                                          {
                                              TargetEntityID = targetHealth.EntityID,
                                              Damage         = FinalDamage,
                                              DamageType     = damageType,
                                              IsCritical     = false // İleride Critical Hit perk'i eklersen burayı da dışarıdan alabiliriz.
                                          });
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
            if(_despawning || !RealtimeView.isOwnedLocallySelf) return;
            _despawning = true;
            HasHit      = true;
            CancelInvoke(nameof(NetworkDestroy));
            Realtime.Destroy(gameObject);
        }
    }
}
