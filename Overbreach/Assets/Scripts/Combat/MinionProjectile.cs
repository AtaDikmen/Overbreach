using System.Collections.Generic;
using Character.Combat;
using Classes;
using UnityEngine;

namespace Combat
{
    public class MinionProjectile : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float speed = 15f;
        [SerializeField] private GameObject castVfx; // Fırlatılırken çıkacak efekt
        [SerializeField] private GameObject hitVFX;  // Çarpma anında çıkacak efekt

        private Transform         _target;
        private int               _targetEntityID;
        private float             _damage;
        private CombatBroadcaster _broadcaster;
        private bool              _hasAuthority; // Sadece Host hasar vurabilir
        private bool              _isHit = false;

        /// <summary>
        /// Mermi üretildiği anda gerekli verilerle başlatılır.
        /// </summary>
        public void Initialize(Transform target, int targetEntityID, float damage, CombatBroadcaster broadcaster, bool hasAuthority)
        {
            _target         = target;
            _targetEntityID = targetEntityID;
            _damage         = damage;
            _broadcaster    = broadcaster;
            _hasAuthority   = hasAuthority;
            
            if(castVfx != null)
                Instantiate(castVfx, transform.position, Quaternion.identity);

            Destroy(gameObject, 3f);
        }

        private void Update()
        {
            if(_isHit || _target == null)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 direction         = (_target.position + Vector3.up * 1f) - transform.position;
            float   distanceThisFrame = speed * Time.deltaTime;

            if(direction.magnitude <= distanceThisFrame)
                HitTarget();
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
                                  DamageType     = 0,
                                  IsCritical     = false
                              };

                _broadcaster.BroadcastHits(new List<CombatHitData> { hitData });
            }

            if(hitVFX != null)
                Instantiate(hitVFX, transform.position, Quaternion.identity);

            Destroy(gameObject);
        }
    }
}
