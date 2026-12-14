using Character;
using Character.Combat;
using Classes;
using Enums;
using UnityEngine;
using VFX;

namespace Combat
{
    public class MinionProjectile : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float speed = 15f;

        [Header("VFX Pool Settings")]
        [SerializeField] private VfxType castVfxType = VfxType.None;
        [SerializeField] private VfxType hitVfxType = VfxType.None;

        private Transform            _target;
        private Collider             _targetCollider;
        private int                  _targetEntityID;
        private float                _damage;
        private CombatBroadcaster    _broadcaster;
        private bool                 _hasAuthority;
        private MinionProjectilePool _pool;
        private HealthController     _health;
        private TrailRenderer[]      _trails;
        private float                _expires;

        internal void BeginFlight(MinionProjectilePool pool)
        {
            _pool    = pool;
            _expires = Time.time + 3f;
            gameObject.SetActive(true);
            _trails ??= GetComponentsInChildren<TrailRenderer>(true);
            foreach(var trail in _trails) trail.Clear();
        }

        internal void Recycle()
        {
            if(_pool == null) return;
            var owner = _pool;
            _pool           = null;
            _target         = null;
            _targetCollider = null;
            _health         = null;
            _broadcaster    = null;
            _vfxPool        = null;
            _hasAuthority   = false;
            _targetEntityID = 0;
            _damage         = 0;
            owner.Return(this);
        }

        private VfxPoolManager _vfxPool;

        /// <summary>
        /// Mermi üretildiği anda gerekli verilerle başlatılır.
        /// </summary>
        public void Initialize(Transform target, int targetEntityID, float damage, CombatBroadcaster broadcaster, bool hasAuthority, VfxPoolManager vfxPool)
        {
            _target         = target;
            _targetEntityID = targetEntityID;
            _damage         = damage;
            _broadcaster    = broadcaster;
            _hasAuthority   = hasAuthority;
            _vfxPool        = vfxPool;

            _health         = target.GetComponentInParent<HealthController>();
            _targetCollider = target.GetComponent<Collider>();
            if(_targetCollider == null || _targetCollider.isTrigger)
                _targetCollider = null;

            if(_vfxPool != null && castVfxType != VfxType.None)
                _vfxPool.PlayVfx(castVfxType, transform.position, transform.rotation);
        }

        private void Update()
        {
            if(Time.time >= _expires || _target == null || !_target.gameObject.activeInHierarchy ||
               _health == null || _health.IsDead || _health.EntityID != _targetEntityID)
            {
                Recycle();
                return;
            }

            var   targetCenterPoint = _targetCollider != null ? _targetCollider.bounds.center : _target.position + Vector3.up * 1f;
            var   direction         = targetCenterPoint - transform.position;
            float distanceThisFrame = speed * Time.deltaTime;

            if(direction.magnitude <= distanceThisFrame)
            {
                transform.position = targetCenterPoint;
                HitTarget();
            }
            else
            {
                transform.Translate(direction.normalized * distanceThisFrame, Space.World);
                transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        private void HitTarget()
        {
            if(_hasAuthority && _broadcaster != null)
            {
                var hitData = new CombatHitData
                              {
                                  TargetEntityID = _targetEntityID,
                                  Damage         = _damage,
                                  DamageType     = DamageType.Default,
                                  IsCritical     = false
                              };

                _broadcaster.BroadcastHit(hitData);
            }

            if(_vfxPool != null && hitVfxType != VfxType.None)
                _vfxPool.PlayVfx(hitVfxType, transform.position, Quaternion.identity);

            Recycle();
        }
    }
}
