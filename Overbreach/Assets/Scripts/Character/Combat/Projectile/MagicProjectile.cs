using Normal.Realtime;
using UnityEngine;

namespace Character.Combat.Projectile
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    public class MagicProjectile : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float _speed = 20f;
        [SerializeField] private float      _lifeTime = 3f;
        [SerializeField] private float      _damage   = 50f;  // GDD: Savaşçı/Okçu/Büyücü dengesi için [cite: 14]
        [SerializeField] private GameObject _impactVfxPrefab; // Çarpma anında çıkacak efekt

        private Rigidbody    _rb;
        private RealtimeView _realtimeView;
        private bool         _hasExploded = false;

        private void Awake()
        {
            _rb           = GetComponent<Rigidbody>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        private void Start()
        {
            // Eğer bu objeyi ben yarattıysam (Otorite bensem), hız veririm.
            // Diğer oyuncular sadece RealtimeTransform sayesinde pozisyonu görür.
            if(_realtimeView.isOwnedLocallySelf)
            {
                _rb.linearVelocity = transform.forward * _speed;

                // Belirli süre sonra kimseye çarpmazsa yok olsun (Memory Leak önlemi)
                Invoke(nameof(NetworkDestroy), _lifeTime);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            // Sadece topun sahibi çarpışmayı hesaplar. 
            // Bu, "Double Damage" (iki kere hasar vurma) hatasını önler.
            if(!_realtimeView.isOwnedLocallySelf) return;
            if(_hasExploded) return;

            // Kendimize veya takım arkadaşımıza çarpmayalım (Friendly Fire logic buraya eklenebilir)
            if(other.CompareTag("Player")) return;

            // Ignore Raycast gibi layerlara çarpmasın
            if(other.gameObject.layer == LayerMask.NameToLayer("Ignore Raycast")) return;
            
            Debug.Log("MagicProjectile: Çarpışma algılandı! Çarpılan nesne: " + other.name);

            // --- HASAR MANTIĞI BURAYA ---
            // IDamageable target = other.GetComponent<IDamageable>();
            // if(target != null) target.TakeDamage(_damage);

            Explode();
        }

        private void Explode()
        {
            _hasExploded = true;

            // 1. Çarpma efektini yarat (Tüm clientlarda görünmesi için Normcore Instantiate gerekebilir 
            // veya sadece görsel olduğu için yerel Instantiate yeterli olabilir. 
            // Bant genişliği için görsel efektleri yerel (Local) yaratmak daha iyidir.)
            if(_impactVfxPrefab != null)
            {
                Instantiate(_impactVfxPrefab, transform.position, Quaternion.identity);
            }

            // 2. Network üzerinden yok et
            NetworkDestroy();
        }

        private void NetworkDestroy()
        {
            if(_realtimeView.isOwnedLocallySelf)
                Realtime.Destroy(gameObject);
        }
    }
}
