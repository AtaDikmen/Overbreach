using UnityEngine;

namespace Character.StateMachine.States
{
    public class GroundedState : CharacterState
    {
        // --- Hareket Değişkenleri ---
        private float _currentSpeedValuesX;
        private float _currentSpeedValuesY;
        private float _velocitySmoothingX;
        private float _velocitySmoothingY;

        // --- Rotasyon Değişkenleri ---
        private float _targetRotationY; // Hedef açı
        private float _rotationVelocity; // SmoothDamp referansı
        // Nişan alırken karakterin kameraya dönme hızı (Daha yüksek = Daha keskin)
        private const float ROTATION_SMOOTH_TIME = 0.05f; 

        // --- Fall Logic ---
        private float _fallTimeout = 0.15f;
        private float _fallTimeoutDelta;

        // --- Cache (Performans) ---
        private Vector3 _cachedMoveDir;
        private Vector3 _cachedFinalMovement;
        private Transform _camTransform;

        public GroundedState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
            if (Camera.main != null)
                _camTransform = Camera.main.transform;
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, true);
            _ctx.Animator.SetBool(_ctx.AnimIDJump, false);
            
            // Yerçekimi başlangıcı
            SetVerticalVelocity(-2f);
            
            _fallTimeoutDelta = _fallTimeout;
        }

        public override void UpdateState()
        {
            // Sadece yerel oyuncu için çalıştır (Normcore kontrolü)
            // StateMachine update içinde kontrol ediliyor ama burada da veri akışını koruyalım.
            
            HandleGravity();
            HandleRotation(); // Önce dön
            HandleLocomotion(); // Sonra yürü
            CheckSwitchStates();
        }

        public override void ExitState() { }

        public override void CheckSwitchStates()
        {
            if (_ctx.IsJumpPressed && _ctx.Controller.isGrounded)
            {
                SwitchState(_factory.Jump());
                return;
            }

            if (_ctx.Controller.isGrounded)
            {
                _fallTimeoutDelta = _fallTimeout;
            }
            else
            {
                if (_fallTimeoutDelta >= 0.0f)
                    _fallTimeoutDelta -= Time.deltaTime;
                else
                    SwitchState(_factory.Air());
            }
        }

        private void HandleGravity()
        {
            if (_ctx.CurrentMovement.y > -2.0f) SetVerticalVelocity(-2f);
        }

        private void HandleRotation()
        {
            if (_camTransform == null) return;

            // 1. Kameranın Y eksenindeki açısını al (Sağ/Sol bakış)
            float cameraYaw = _camTransform.eulerAngles.y;

            // 2. Hedef açıyı belirle
            _targetRotationY = cameraYaw;

            // 3. Karakterin açısını kameranın açısına yumuşakça eşitle
            float smoothRotation = Mathf.SmoothDampAngle(
                _ctx.transform.eulerAngles.y, 
                _targetRotationY, 
                ref _rotationVelocity, 
                ROTATION_SMOOTH_TIME
            );

            // 4. Dönüşü uygula
            _ctx.transform.rotation = Quaternion.Euler(0.0f, smoothRotation, 0.0f);
        }

        private void HandleLocomotion()
        {
            float inputX = _ctx.CurrentMovementInput.x; // Strafe (A-D)
            float inputY = _ctx.CurrentMovementInput.y; // Forward (W-S)

            // Hız Belirleme
            float targetSpeed = _ctx.MoveSpeed;
            if (_ctx.IsSprintPressed) targetSpeed = _ctx.SprintSpeed;
            if (Mathf.Abs(inputX) < 0.01f && Mathf.Abs(inputY) < 0.01f) targetSpeed = 0f;

            // Animator Smoothing
            _currentSpeedValuesX = Mathf.SmoothDamp(_currentSpeedValuesX, inputX, ref _velocitySmoothingX, 0.1f);
            _currentSpeedValuesY = Mathf.SmoothDamp(_currentSpeedValuesY, inputY, ref _velocitySmoothingY, 0.1f);

            // Hareket Yönü Hesabı (Karakterin Dönüşüne Göre)
            // Karakter zaten kamerayla aynı yöne döndüğü için (HandleRotation sayesinde):
            // transform.forward = İleri (Kameranın baktığı yer)
            // transform.right = Sağ
            _cachedMoveDir = (_ctx.transform.forward * inputY) + (_ctx.transform.right * inputX);

            if (_cachedMoveDir.sqrMagnitude > 1f) _cachedMoveDir.Normalize();

            _cachedFinalMovement = _cachedMoveDir * targetSpeed;

            // Hareketi uygula (Y eksenini koru)
            _ctx.CurrentMovement = new Vector3(
                _cachedFinalMovement.x,
                _ctx.CurrentMovement.y,
                _cachedFinalMovement.z
            );

            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);

            // Animator Parametreleri
            _ctx.Animator.SetFloat(_ctx.AnimIDInputX, _currentSpeedValuesX);
            _ctx.Animator.SetFloat(_ctx.AnimIDInputZ, _currentSpeedValuesY);
        }

        private void SetVerticalVelocity(float yValue)
        {
            Vector3 move = _ctx.CurrentMovement;
            move.y = yValue;
            _ctx.CurrentMovement = move;
        }
    }
}