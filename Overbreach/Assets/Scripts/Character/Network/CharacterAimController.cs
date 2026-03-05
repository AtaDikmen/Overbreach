using Normal.Realtime;
using UnityEngine;

namespace Character.Network
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(RealtimeView))]
    public class CharacterAimController : RealtimeComponent<CharacterAimModel>
    {
        [Header("IK Settings")]
        [SerializeField] private Transform _spineBone; // Inspector'dan ata (Chest veya UpperSpine)
        [SerializeField] private float _lookWeight = 1.0f;
        [SerializeField] private float _bodyWeight = 0.3f;
        [SerializeField] private float _headWeight = 0.8f;
        [SerializeField] private float _clampWeight = 0.5f;
        
        [Header("Limits")]
        [SerializeField] private float _minPitch = -60f; // Aşağı bakma limiti
        [SerializeField] private float _maxPitch = 60f;  // Yukarı bakma limiti

        private Animator _animator;
        private Transform _mainCamera;
        
        // Multiplayer'da local oyuncunun baktığı yer
        public float CurrentPitch { get; private set; }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if(Camera.main != null) _mainCamera = Camera.main.transform;
        }

        private void Update()
        {
            // Sadece kendi karakterimiz için hesaplama yapıp modele yazıyoruz
            if (realtimeView.isOwnedLocallySelf)
            {
                CalculateLocalPitch();
            }
        }

        private void CalculateLocalPitch()
        {
            if (_mainCamera == null) return;

            // Kameranın dikey açısını al
            float pitch = _mainCamera.eulerAngles.x;
            
            // Unity açıyı 0-360 arası verir, bunu -180/+180 formatına çevirelim
            if (pitch > 180) pitch -= 360;

            // Limitle
            pitch = Mathf.Clamp(pitch, _minPitch, _maxPitch);

            // Değeri sakla
            CurrentPitch = pitch;

            // AĞA GÖNDER (Modeli güncelle)
            if (model != null)
            {
                model.aimPitch = pitch;
            }
        }

        // Unity'nin IK Callback fonksiyonu
        private void OnAnimatorIK(int layerIndex)
        {
            if (!_animator) return;

            // Hangi pitch değerini kullanacağız?
            // Kendimizsek: Anlık hesaplanan (Gecikmesiz)
            // Başkasıysak: Ağdan gelen (Model)
            float targetPitch = realtimeView.isOwnedLocallySelf ? CurrentPitch : (model != null ? model.aimPitch : 0f);

            // IK Hedefi Oluşturma
            // Karakterin kafasının baktığı yerden ileriye doğru hayali bir nokta oluşturuyoruz
            // Ancak bu noktayı pitch açısına göre yukarı/aşağı kaldırıyoruz.
            
            // Temel kafa pozisyonu
            Vector3 lookAtPos = _animator.GetBoneTransform(HumanBodyBones.Head).position;
            
            // Karakterin baktığı yön (Y ekseni)
            Vector3 forward = transform.forward;
            
            // Bu yönü dikeyde (Pitch) döndür
            Quaternion rotation = Quaternion.AngleAxis(targetPitch, transform.right);
            Vector3 finalDir = rotation * forward;

            // Hedef nokta (Kafadan 10 metre ilerisi)
            lookAtPos += finalDir * 10.0f;

            // IK Uygula
            _animator.SetLookAtWeight(_lookWeight, _bodyWeight, _headWeight, _headWeight, _clampWeight);
            _animator.SetLookAtPosition(lookAtPos);
            
            // İsteğe bağlı: Spine kemiğini manuel bükme (Daha agresif bir aim görüntüsü için)
            if (_spineBone != null)
            {
                // Bu biraz daha ileri matematik gerektirir, şimdilik SetLookAtPosition yeterli olacaktır.
                // Eğer yetmezse buraya ekleme yaparız.
            }
        }
    }
}