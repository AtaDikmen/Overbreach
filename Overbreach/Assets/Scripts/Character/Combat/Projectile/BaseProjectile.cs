using Interfaces;
using Normal.Realtime;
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
        [SerializeField] protected float      _lifeTime = 3f;
        [SerializeField] protected float      _damage   = 20f;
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
            // Hız verme yetkisi sadece bu mermiyi yaratan kişidedir
            if(_realtimeView.isOwnedLocallySelf)
            {
                _rb.linearVelocity = transform.forward * _speed;
                // Network trafiğini şişirmemek için süre dolunca yok et
                Invoke(nameof(NetworkDestroy), _lifeTime);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (OwnerBroadcaster == null || !OwnerBroadcaster.GetComponent<RealtimeView>().isOwnedLocallySelf) return;

            RealtimeView targetView = other.GetComponent<RealtimeView>();

            if (targetView != null)
            {
                int targetID = targetView.ownerIDSelf; 

                // Saldırıyı duyur
                OwnerBroadcaster.AnnounceAttack(targetID, _damage);
                
                // Efekti oynat (Opsiyonel: Eğer efekt herkes görsün isteniyorsa Broadcaster üzerinden efekt event'i de atılabilir)
                OnHitVisuals(other);
                NetworkDestroy();
            }
            else 
            {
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
