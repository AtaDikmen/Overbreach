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

        [SerializeField, Range(1, 20)] private float aimTolerance = 6f;
        [Header("Shot feedback")]
        [SerializeField] private ParticleSystem shotFlash;
        [SerializeField]         private Transform movingHead;
        [SerializeField, Min(0)] private float     recoilDistance = 0.24f;

        private Vector3   _restPosition;
        private float     _shotTime = float.NegativeInfinity;
        private TowerSync _sync;
        private Transform _muzzle;
        private Transform _lastTarget;
        private Collider  _targetCollider;

        public bool IsAligned(Vector3 target) =>
            _muzzle != null && Vector3.Angle(_muzzle.forward, target - _muzzle.position) <= aimTolerance;

        private void Awake()
        {
            _sync   = GetComponent<TowerSync>();
            _muzzle = GetComponent<TowerController>().FirePoint;
            if(movingHead != null) _restPosition = movingHead.localPosition;
        }

        public void PlayShot()
        {
            _shotTime = Time.time;
            if(shotFlash != null) shotFlash.Play(true);
        }

        private void LateUpdate()
        {
            if(movingHead == null || _muzzle == null || float.IsNegativeInfinity(_shotTime)) return;
            float age    = Time.time - _shotTime;
            float weight = age < 0.045f ? age / 0.045f : 1f - Mathf.SmoothStep(0, 1, (age - 0.045f) / 0.19f);
            var   offset = movingHead.parent.InverseTransformVector(_muzzle.forward * (weight * recoilDistance));
            movingHead.localPosition = _restPosition - offset;
            if(age >= 0.235f) _shotTime = float.NegativeInfinity;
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
            if(_lastTarget != target || _targetCollider == null || !_targetCollider.enabled)
            {
                _lastTarget     = target;
                _targetCollider = target.GetComponentInChildren<Collider>();
            }
            var targetPos = _targetCollider != null
                ? _targetCollider.bounds.center
                : target.position + (Vector3.up * 1.0f);

            // 1. YATAY ROTASYON (Horizontal Base) - Sadece Y Ekseninde Dönüş
            var horizontalDir = targetPos - horizontalBase.position;
            horizontalDir.y = 0f;

            if(horizontalDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetHorizontalRot = Quaternion.LookRotation(horizontalDir);
                horizontalBase.rotation = Quaternion.Slerp(horizontalBase.rotation, targetHorizontalRot, Time.deltaTime * rotationSpeed);
            }

            // The imported pivot's local forward points up. Measure from the actual muzzle.
            if(_muzzle == null) return;
            Vector3 toTarget = targetPos - _muzzle.position;
            Vector3 planar   = Vector3.ProjectOnPlane(toTarget, horizontalBase.right);
            if(planar.sqrMagnitude < 0.0001f) return;
            float correction = Vector3.SignedAngle(_muzzle.forward, planar, horizontalBase.right);
            float current    = Mathf.DeltaAngle(0, verticalGun.localEulerAngles.x);
            float pitch      = Mathf.Clamp(current + correction, pitchLimitMin, pitchLimitMax);
            verticalGun.localRotation = Quaternion.Euler(Mathf.Lerp(current, pitch, Time.deltaTime * rotationSpeed), 0, 0);
        }

        private void ReturnToIdle()
        {
            horizontalBase.localRotation = Quaternion.Slerp(horizontalBase.localRotation, Quaternion.identity, Time.deltaTime * (rotationSpeed * 0.5f));
            verticalGun.localRotation    = Quaternion.Slerp(verticalGun.localRotation, Quaternion.identity, Time.deltaTime * (rotationSpeed * 0.5f));
        }
    }
}
