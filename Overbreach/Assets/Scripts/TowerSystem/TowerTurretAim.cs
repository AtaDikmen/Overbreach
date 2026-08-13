using Core.Managers;
using UnityEngine;

namespace TowerSystem
{
    [RequireComponent(typeof(TowerController))]
    [RequireComponent(typeof(TowerSync))]
    public class TowerTurretAim : MonoBehaviour
    {
        [Header("Turret Parts")]
        [Tooltip("Sadece sağa ve sola (Y ekseni) dönecek olan alt gövde.")]
        [SerializeField] private Transform horizontalBase;
        [Tooltip("Sadece aşağı ve yukarı (X ekseni) dönecek olan silah/namlu kısmı.")]
        [SerializeField] private Transform verticalGun;

        [Header("Aim Settings")]
        [SerializeField] private float rotationSpeed = 12f;
        [SerializeField] private float pitchLimitMin = -60f;
        [SerializeField] private float pitchLimitMax = 90f;

        private TowerSync _sync;

        private void Awake()
        {
            _sync = GetComponent<TowerSync>();
        }

        private void Update()
        {
            // Senkronize edilmiş hedef ID'sini state üzerinden oku
            int targetId = _sync.TargetEntityID;

            if(targetId != 0)
            {
                // EntityRegistry üzerinden hedef Transform'u lokal cihazda bul
                var targetTransform = EntityRegistry.GetTransform(targetId);

                if(targetTransform != null)
                {
                    AimAtTarget(targetTransform);
                    return;
                }
            }

            // Hedef yoksa veya öldüyse varsayılan pozisyona dön
            ReturnToIdle();
        }

        private void AimAtTarget(Transform target)
        {
            var targetCollider = target.GetComponent<Collider>() ?? target.GetComponentInChildren<Collider>();
            var targetPos = targetCollider != null
                ? targetCollider.bounds.center
                : target.position + (Vector3.up * 1.0f);

            // 1. YATAY ROTASYON (Horizontal Base) - Sadece Y Ekseninde Dönüş
            var horizontalDir = targetPos - horizontalBase.position;
            horizontalDir.y = 0f;

            if(horizontalDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetHorizontalRot = Quaternion.LookRotation(horizontalDir);
                horizontalBase.rotation = Quaternion.Slerp(horizontalBase.rotation, targetHorizontalRot, Time.deltaTime * rotationSpeed);
            }

            // 2. DİKEY ROTASYON (Vertical Gun) - Sadece Local X Ekseninde Dönüş
            var verticalDir = targetPos - verticalGun.position;
            if(verticalDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetLookRot = Quaternion.LookRotation(verticalDir);

                // Namlunun parent'ına göre local rotasyonunu buluyoruz ki kule kendi ekseni etrafında dönerken bozulma olmasın
                Quaternion localTargetRot = Quaternion.Inverse(verticalGun.parent.rotation) * targetLookRot;

                float pitch            = localTargetRot.eulerAngles.x;
                if(pitch > 180f) pitch -= 360f;

                pitch = Mathf.Clamp(pitch, pitchLimitMin, pitchLimitMax);

                // Sadece X ekseninde (Pitch) rotasyon veriyoruz.
                var finalLocalRot = Quaternion.Euler(pitch, 0f, 0f);
                verticalGun.localRotation = Quaternion.Slerp(verticalGun.localRotation, finalLocalRot, Time.deltaTime * rotationSpeed);
            }
        }

        private void ReturnToIdle()
        {
            horizontalBase.localRotation = Quaternion.Slerp(horizontalBase.localRotation, Quaternion.identity, Time.deltaTime * (rotationSpeed * 0.5f));
            verticalGun.localRotation    = Quaternion.Slerp(verticalGun.localRotation, Quaternion.identity, Time.deltaTime * (rotationSpeed * 0.5f));
        }
    }
}
