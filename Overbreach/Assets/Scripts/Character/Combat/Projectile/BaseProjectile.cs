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

        internal float FlightSpeed => speed;
        public   float TravelRange => speed * lifeTime;

        // The broad slash volume hits enemies. Only its central path collides with scenery.
        public virtual float   WorldRadius => 0.09f;
        private        bool    _aimed;
        private        Vector3 _previousPosition;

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
        public void Initialize(CombatBroadcaster owner, NetworkVfxManager vfxManager, Vector3 direction, float absoluteDamage, bool aimed = false)
        {
            OwnerBroadcaster = owner;
            VfxManager       = vfxManager;
            FinalDamage      = absoluteDamage;

            if(RealtimeView.isOwnedLocallySelf)
            {
                _aimed            = aimed;
                _previousPosition = Rb.position;
                PlayCastVfx();
                Rb.linearVelocity = direction * speed;
                Invoke(nameof(NetworkDestroy), lifeTime);
            }
        }

        // Sweep the segment travelled between physics steps so thin cover cannot be skipped.
        protected void FixedUpdate()
        {
            if(!_aimed || HasHit || !RealtimeView.isOwnedLocallySelf || !CheckOwner()) return;
            if(!StopAtCover(Rb.position)) _previousPosition = Rb.position;
        }

        protected bool StopAtCover(Vector3 destination)
        {
            if(!_aimed || OwnerBroadcaster == null) return false;
            Vector3 step = destination - _previousPosition;
            if(step.sqrMagnitude < 0.000001f) return false;
            var owner = OwnerBroadcaster.transform;
            if(!ProjectileAim.WorldHit(new Ray(_previousPosition, step), step.magnitude, WorldRadius,
                   owner, GetEntityTeam(owner), out var hit)) return false;
            PlayImpactVfx(hit.point);
            NetworkDestroy();
            return true;
        }

        protected bool IgnoreContact(Collider other)
        {
            if(!_aimed) return false;
            if(other.transform.IsChildOf(OwnerBroadcaster.transform) || ((1 << other.gameObject.layer) & Physics.DefaultRaycastLayers) == 0)
                return true;
            // Character contacts use the damage collider. Scenery is handled by the sweep.
            if(other.isTrigger || other.GetComponentInParent<HealthController>() == null) return true;
            return StopAtCover(other.ClosestPoint(Rb.position));
        }

        protected virtual void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;
            if(HasHit || !CheckOwner() || IgnoreContact(other)) return;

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
            if(OwnerBroadcaster && OwnerBroadcaster.BlockedByTower(entityId)) return;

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
