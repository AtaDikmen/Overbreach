using UnityEngine;

namespace Character.StateMachine.States
{
    public class GroundedState : CharacterState
    {
        private float _currentSpeedValues;
        private float _velocitySmoothing;
        private float _fallTimeout = 0.15f;
        private float _fallTimeoutDelta;

        private float _currentSpeedValuesX; // Strafe X (Sağ/Sol) için smooth değer
        private float _currentSpeedValuesY; // Strafe Y (İleri/Geri) için smooth değer
        private float _velocitySmoothingX;
        private float _velocitySmoothingY;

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
            HandleRotation();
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

        private void HandleRotation()
        {
            if(_ctx.MainCameraTransform == null) return;

            // SADECE Y EKSENİNDE DÖN (Gövdeyi kameraya kilitle)
            Vector3 cameraForward = _ctx.MainCameraTransform.forward;
            cameraForward.y = 0f; // Yere paralel olsun

            if(cameraForward.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(cameraForward);
                // Çok hızlı dönmeli çünkü aim alıyoruz
                _ctx.transform.rotation = Quaternion.Slerp(
                    _ctx.transform.rotation,
                    targetRotation,
                    20f * Time.deltaTime // Dönüş hızını artırdık
                );
            }
        }

        private void HandleLocomotion()
        {
            // Inputlar
            float inputX = _ctx.CurrentMovementInput.x; // A - D
            float inputY = _ctx.CurrentMovementInput.y; // W - S

            // HIZ AYARI
            float targetSpeed                          = _ctx.RunSpeed;
            if(_ctx.IsSprintPressed) targetSpeed       = _ctx.SprintSpeed;
            if(inputX == 0 && inputY == 0) targetSpeed = 0f;

            // ANIMATOR DEĞERLERİ (STRAFE İÇİN)
            // Inputları direkt blend tree'ye vermiyoruz, smooth ediyoruz
            // Blend Tree'de X: Horizontal, Y: Vertical olmalı.

            _currentSpeedValuesX = Mathf.SmoothDamp(_currentSpeedValuesX, inputX, ref _velocitySmoothingX, 0.1f);
            _currentSpeedValuesY = Mathf.SmoothDamp(_currentSpeedValuesY, inputY, ref _velocitySmoothingY, 0.1f);

            // KARAKTERİ HAREKET ETTİR
            // Karakter zaten kameraya dönük olduğu için, 
            // transform.forward = İleri, transform.right = Sağ demektir.

            Vector3 moveDir = (_ctx.transform.forward * inputY) + (_ctx.transform.right * inputX);
            moveDir.Normalize(); // Çapraz gidince hızlanmasın

            // Hızı uygula
            Vector3 finalMovement = moveDir * targetSpeed;

            // Y eksenini koru (Gravity)
            _ctx.CurrentMovement = new Vector3(finalMovement.x, _ctx.CurrentMovement.y, finalMovement.z);
            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);

            // ANIMATOR GÜNCELLE
            // Blend Tree'nin -1 ile 1 arasında değer aldığını varsayıyoruz
            _ctx.Animator.SetFloat(_ctx.AnimIDInputX, _currentSpeedValuesX);
            _ctx.Animator.SetFloat(_ctx.AnimIDInputZ, _currentSpeedValuesY);
        }
    }
}
