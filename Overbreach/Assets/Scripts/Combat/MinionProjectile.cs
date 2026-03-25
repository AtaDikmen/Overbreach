using System.Collections.Generic;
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
        [SerializeField] private VfxType hitVfxType  = VfxType.None;

        private Transform         _target;
        private Collider          _targetCollider;
        private int               _targetEntityID;
        private float             _damage;
        private CombatBroadcaster _broadcaster;
        private bool              _hasAuthority;
        private bool              _isHit = false;
        private VfxPoolManager    _vfxPool;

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

            // Hedefin asıl fiziksel merkezini bulmak için katı (Solid) collider'ını bulup önbelleğe alıyoruz
            if(_target != null)
            {
                var colliders = _target.GetComponentsInChildren<Collider>();
                foreach(var col in colliders)
                {
                    if(!col.isTrigger)
                    {
                        _targetCollider = col;
                        break;
                    }
                }
            }

            if (_vfxPool != null && castVfxType != VfxType.None)
                _vfxPool.PlayVfx(castVfxType, transform.position, transform.rotation);

            Destroy(gameObject, 3f);
        }

        private void Update()
        {
            if(_isHit || _target == null)
            {
                Destroy(gameObject);
                return;
            }

            var   targetCenterPoint = _targetCollider != null ? _targetCollider.bounds.center : _target.position + Vector3.up * 1f;
            var   direction         = targetCenterPoint - transform.position;
            float distanceThisFrame = speed * Time.deltaTime;

            if(direction.magnitude <= distanceThisFrame)
            {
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
            _isHit = true;

            if(_hasAuthority && _broadcaster != null)
            {
                var hitData = new CombatHitData
                              {
                                  TargetEntityID = _targetEntityID,
                                  Damage         = _damage,
                                  DamageType     = DamageType.Default,
                                  IsCritical     = false
                              };

                _broadcaster.BroadcastHits(new List<CombatHitData> { hitData });
            }

            if (_vfxPool != null && hitVfxType != VfxType.None)
                _vfxPool.PlayVfx(hitVfxType, transform.position, Quaternion.identity);

            Destroy(gameObject);
        }
    }
}
