using Normal.Realtime;
using UnityEngine;

namespace Character.Network
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(RealtimeView))]
    public class CharacterAimController : RealtimeComponent<CharacterAimModel>
    {
        [Header("IK Settings")]
        [SerializeField] private float lookWeight = 1.0f;
        [SerializeField] private float bodyWeight  = 0.3f;
        [SerializeField] private float headWeight  = 0.8f;
        [SerializeField] private float clampWeight = 0.5f;

        [Header("Limits")]
        [SerializeField] private float minPitch = -60f;
        [SerializeField] private float maxPitch = 60f;
        [Tooltip("Network trafiğini azaltmak için minimum değişim eşiği")]
        [SerializeField] private float networkThreshold = 0.5f;

        [SerializeField] private CharacterCore Core;

        private Animator  _animator;
        private Transform _mainCamera;

        private float CurrentPitch { get; set; }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        private void Start()
        {
            if(Camera.main != null) _mainCamera = Camera.main.transform;
        }

        private void Update()
        {
            if(realtimeView.isOwnedLocallySelf)
                CalculateLocalPitch();
        }

        private void CalculateLocalPitch()
        {
            if(Core.HealthController.IsDead || !Core.StateMachine.InputEnabled)
                return;

            if(_mainCamera == null)
            {
                if(Camera.main != null) _mainCamera = Camera.main.transform;
                return;
            }

            float pitch           = _mainCamera.eulerAngles.x;
            if(pitch > 180) pitch -= 360;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            CurrentPitch = pitch;

            if(model != null)
            {
                if(Mathf.Abs(model.aimPitch - pitch) > networkThreshold)
                    model.aimPitch = pitch;
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if(!_animator) return;

            float targetPitch = realtimeView.isOwnedLocallySelf ? CurrentPitch : model?.aimPitch ?? 0f;

            Vector3 headPos   = _animator.GetBoneTransform(HumanBodyBones.Head).position;
            Vector3 lookDir   = Quaternion.AngleAxis(targetPitch, transform.right) * transform.forward;
            Vector3 lookAtPos = headPos + (lookDir * 10.0f);

            _animator.SetLookAtWeight(lookWeight, bodyWeight, headWeight, headWeight, clampWeight);
            _animator.SetLookAtPosition(lookAtPos);
        }
    }
}
