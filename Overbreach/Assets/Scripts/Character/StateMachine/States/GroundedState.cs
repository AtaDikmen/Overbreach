using UnityEngine;

namespace Character.StateMachine.States
{
    public class GroundedState : CharacterState
    {
        private float _currentSpeedValues;
        private float _velocitySmoothing;
        private float _fallTimeout = 0.15f;
        private float _fallTimeoutDelta;

        public GroundedState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, true);
            _ctx.Animator.SetBool(_ctx.AnimIDJump, false);

            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, -2f, _ctx.CurrentMovement.z);
            _fallTimeoutDelta    = _fallTimeout;
        }

        public override void UpdateState()
        {
            HandleGravity();
            HandleLocomotion();
            CheckSwitchStates();
        }

        public override void ExitState()
        {
        }

        public override void CheckSwitchStates()
        {
            if(_ctx.IsJumpPressed && _ctx.Controller.isGrounded)
            {
                SwitchState(_factory.Jump());
                return;
            }

            if(_ctx.Controller.isGrounded)
            {
                _fallTimeoutDelta = _fallTimeout;
            }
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
            if(_ctx.CurrentMovement.y > -2.0f)
                _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, -2f, _ctx.CurrentMovement.z);
        }

        private void HandleLocomotion()
        {
            // Eğer kamera yoksa (Hata koruması)
            if(_ctx.MainCameraTransform == null) return;

            // 1. INPUT OKUMA
            float h = _ctx.CurrentMovementInput.x;
            float v = _ctx.CurrentMovementInput.y;

            // 2. KAMERA YÖNÜNÜ AL (Y eksenini sıfırla)
            Vector3 cameraForward = _ctx.MainCameraTransform.forward;
            Vector3 cameraRight   = _ctx.MainCameraTransform.right;

            cameraForward.y = 0f;
            cameraRight.y   = 0f;
            cameraForward.Normalize();
            cameraRight.Normalize();

            // 3. KARAKTER ROTASYONU (Strafing Mantığı)
            // Karakteri DAİMA kameranın baktığı yere döndürüyoruz.
            // NOT: Eğer Cinemachine "World Space" modunda değilse ve karakterin çocuğuyşsa, 
            // burada da dönme sorunu olabilir. Cinemachine ayarlarını kontrol etmelisin.

            if(cameraForward != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(cameraForward);
                _ctx.transform.rotation = Quaternion.Slerp(
                    _ctx.transform.rotation,
                    targetRotation,
                    _ctx.RotationSpeed * Time.deltaTime
                );
            }

            // 4. HIZ VE BLEND TREE HESABI
            float targetSpeed     = _ctx.RunSpeed;
            float blendTreeTarget = 0f;

            // Input var mı?
            if(_ctx.CurrentMovementInput.sqrMagnitude > 0.01f)
            {
                if(_ctx.IsSprintPressed)
                {
                    targetSpeed     = _ctx.SprintSpeed;
                    blendTreeTarget = 2.0f; // Sprint
                }
                else
                {
                    targetSpeed     = _ctx.RunSpeed;
                    blendTreeTarget = 1.0f; // Run
                }
            }
            else
            {
                targetSpeed     = 0f;
                blendTreeTarget = 0f;
            }

            // Smooth geçiş
            _currentSpeedValues = Mathf.SmoothDamp(_currentSpeedValues, blendTreeTarget, ref _velocitySmoothing, 0.1f);

            // 5. HAREKET YÖNÜ HESABI
            // Kamera yönüne göre hareket vektörünü oluşturuyoruz
            Vector3 moveDir = (cameraForward * v + cameraRight * h).normalized;

            // Gerçek hareket hızı
            float currentRealSpeed = (_currentSpeedValues > 1.1f)
                ? Mathf.Lerp(_ctx.RunSpeed, _ctx.SprintSpeed, (_currentSpeedValues - 1f))
                : Mathf.Lerp(0, _ctx.RunSpeed, _currentSpeedValues);

            Vector3 finalMovement = moveDir * currentRealSpeed;

            // Character Controller'a uygula
            _ctx.CurrentMovement = new Vector3(finalMovement.x, _ctx.CurrentMovement.y, finalMovement.z);
            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);

            _ctx.Animator.SetFloat(_ctx.AnimIDInputX, h * _currentSpeedValues, 0.1f, Time.deltaTime);
            _ctx.Animator.SetFloat(_ctx.AnimIDInputZ, v * _currentSpeedValues, 0.1f, Time.deltaTime);
        }
    }
}
