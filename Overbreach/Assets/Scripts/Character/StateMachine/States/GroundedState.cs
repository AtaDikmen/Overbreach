using UnityEngine;

namespace Character.StateMachine.States
{
    public class GroundedState : CharacterState
    {
        private float _currentAnimX;
        private float _currentAnimZ;
        private float _animSmoothingX;
        private float _animSmoothingZ;

        private       float _targetRotationY;
        private       float _rotationVelocity;
        private const float ROTATION_SMOOTH_TIME = 0.05f;

        private readonly float _fallTimeout = 0.15f;
        private          float _fallTimeoutDelta;

        private Vector3   _cachedMoveDir;
        private Transform _camTransform;

        private float _stepTimer;
        private const float BASE_STEP_INTERVAL = 0.35f;

        public GroundedState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
            if(Camera.main != null)
                _camTransform = Camera.main.transform;
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, true);
            _ctx.Animator.SetBool(_ctx.AnimIDJump, false);
            _fallTimeoutDelta = _fallTimeout;
            SetVerticalVelocity(-2f);
            _stepTimer = BASE_STEP_INTERVAL * 0.5f;
        }

        public override void UpdateState()
        {
            if(_ctx.Controller == null || !_ctx.Controller.enabled) return;

            HandleGravity();
            HandleRotation();
            HandleLocomotion();
            CheckSwitchStates();
        }

        public override void ExitState()
        {
        }

        public override void CheckSwitchStates()
        {
            if(!_ctx.Controller.enabled) return;

            if(_ctx.ConsumeJumpInput())
            {
                SwitchState(_factory.Jump());
                return;
            }

            if(_ctx.Controller.isGrounded)
                _fallTimeoutDelta = _fallTimeout;
            else
            {
                if(_fallTimeoutDelta >= 0.0f)
                    _fallTimeoutDelta -= Time.deltaTime;
                else
                    SwitchState(_factory.Air());
            }
        }

        private void HandleGravity()
        {
            // Yokuş aşağı inerken karakterin yere yapışması için (Stick to Ground) -10f uyguluyoruz.
            // Sadece Y ekseninde yukarı gitmiyorsa (örneğin ufak bir tepeye çıkmıyorsa) uygula.
            if(_ctx.CurrentMovement.y <= 0.0f)
                SetVerticalVelocity(-10f);
        }

        private void HandleRotation()
        {
            if(_camTransform == null) return;

            float cameraYaw = _camTransform.eulerAngles.y;
            _targetRotationY = cameraYaw;

            float smoothRotation = Mathf.SmoothDampAngle(
                _ctx.transform.eulerAngles.y,
                _targetRotationY,
                ref _rotationVelocity,
                ROTATION_SMOOTH_TIME
            );

            _ctx.transform.rotation = Quaternion.Euler(0.0f, smoothRotation, 0.0f);
        }

        private void HandleLocomotion()
        {
            if(!_ctx.Controller.enabled) return;

            // 1. Raw Input (Klavyeden gelen yön - WASD)
            var  inputDir = _ctx.CurrentMovementInput;
            bool isMoving = inputDir.sqrMagnitude > 0.01f;

            if(isMoving && inputDir.sqrMagnitude > 1f)
                inputDir.Normalize();

            // 2. Fiziksel Hareket Hesabı (Anlık MoveSpeed ile)
            float currentMoveSpeed = _ctx.MoveSpeed;
            if(!isMoving)
                currentMoveSpeed = 0f;

            _cachedMoveDir = (_ctx.transform.forward * inputDir.y) + (_ctx.transform.right * inputDir.x);

            _ctx.CurrentMovement = new Vector3(
                _cachedMoveDir.x * currentMoveSpeed,
                _ctx.CurrentMovement.y,
                _cachedMoveDir.z * currentMoveSpeed
            );

            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);

            // 3. Blend Tree Pozisyonu (SADECE INPUT İLE SÜRÜLÜR)
            // Oyuncu W'ye tam basıyorsa (y=1), karakterin hızı ne olursa olsun Blend Tree (0, 1) Run noktasına gider.
            float targetAnimX = inputDir.x;
            float targetAnimZ = inputDir.y;

            _currentAnimX = Mathf.SmoothDamp(_currentAnimX, targetAnimX, ref _animSmoothingX, 0.1f);
            _currentAnimZ = Mathf.SmoothDamp(_currentAnimZ, targetAnimZ, ref _animSmoothingZ, 0.1f);

            _ctx.Animator.SetFloat(_ctx.AnimIDAnimX, _currentAnimX);
            _ctx.Animator.SetFloat(_ctx.AnimIDAnimZ, _currentAnimZ);
            _ctx.Animator.SetBool(_ctx.AnimIDIsMoving, isMoving);

            // 4. Foot-Sliding (Ayak Kayması) Önleme Matematiği
            // Anlık Hız / Referans Tasarım Hızı
            float speedMultiplier = currentMoveSpeed / _ctx.ReferenceRunSpeed;
            float finalMultiplier = isMoving ? speedMultiplier : 1f;

            _ctx.Animator.SetFloat(_ctx.AnimIDSpeedMultiplier, finalMultiplier);

            // 5. VIRTUAL STEP CYCLE (Ayak Sesi Yönetimi)
            if(isMoving && _ctx.Controller.isGrounded)
            {
                // Timer'ı animasyon oynatma hızına göre (speedMultiplier) scale ederek azalt.
                _stepTimer -= Time.deltaTime * speedMultiplier;

                if(_stepTimer <= 0f)
                {
                    PlayFootstepSound();
                    _stepTimer = BASE_STEP_INTERVAL;
                }
            }
            else
            {
                // Durduğunda, tekrar yürümeye başlar başlamaz spam yapmasın diye timer'ı yarılama mantığı kullan.
                _stepTimer = BASE_STEP_INTERVAL * 0.3f;
            }
        }

        private void SetVerticalVelocity(float yValue)
        {
            Vector3 move = _ctx.CurrentMovement;
            move.y               = yValue;
            _ctx.CurrentMovement = move;
        }

        private void PlayFootstepSound()
        {
            if(_ctx.Core.ClassData != null && _ctx.Core.ClassData.FootstepSound != Enums.SoundType.None)
                _ctx.Core.AudioPool.PlayLocalSound(_ctx.Core.ClassData.FootstepSound, _ctx.transform.position);
        }
    }
}
