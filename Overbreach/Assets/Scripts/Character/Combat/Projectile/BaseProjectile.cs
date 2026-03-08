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
        [SerializeField] protected float _speed = 20f;
        [SerializeField] protected float      _lifeTime         = 3f;
        [SerializeField] protected float      _damageMultiplier = 1.0f;
        [SerializeField] protected GameObject _hitVfxPrefab;

        public CombatBroadcaster OwnerBroadcaster;

        protected Rigidbody    _rb;
        protected RealtimeView _realtimeView;
        protected bool         _hasHit = false;

        protected virtual void Awake()
        {
            _rb           = GetComponent<Rigidbody>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        protected virtual void Start()
        {
            if(_realtimeView.isOwnedLocallySelf)
            {
                _rb.linearVelocity = transform.forward * _speed;
                Invoke(nameof(NetworkDestroy), _lifeTime);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            if(OwnerBroadcaster == null || _hasHit) return;

            if(other.gameObject == OwnerBroadcaster.gameObject) return;

            HealthController targetHealth = other.GetComponent<HealthController>();

            if(targetHealth != null && targetHealth.EntityID != 0)
            {
                _hasHit = true;

                var   stats    = OwnerBroadcaster.GetComponent<StatsController>();
                float baseDmg  = stats != null ? stats.Damage.Value : 10f;
                float finalDmg = baseDmg * _damageMultiplier;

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
                _hasHit = true;
                OnHitVisuals(other);
                NetworkDestroy();
            }
        }

        protected virtual void OnHitVisuals(Collider other)
        {
            if(_hitVfxPrefab != null)
                Instantiate(_hitVfxPrefab, transform.position, Quaternion.identity);
        }

        protected void NetworkDestroy()
        {
            if(_realtimeView.isOwnedLocallySelf)
                Realtime.Destroy(gameObject);
        }
    }
}
