using UnityEngine;

namespace Character.StateMachine.States
{
    public class AirState : CharacterState
    {
        // Cache
        private Transform _camTransform;

        // Rotasyon (Grounded ile aynı hissiyat için)
        private       float _targetRotationY;
        private       float _rotationVelocity;
        private const float ROTATION_SMOOTH_TIME = 0.05f;

        public AirState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
            if(Camera.main != null)
                _camTransform = Camera.main.transform;
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, false);
        }

        public override void UpdateState()
        {
            CheckSwitchStates();

            ApplyGravity();
            HandleRotation();
            HandleAirMovement();
            UpdateAnimator();
        }

        public override void ExitState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, true);
        }

        public override void CheckSwitchStates()
        {
            if(_ctx.Controller.isGrounded && _ctx.CurrentMovement.y < 0.1f)
                SwitchState(_factory.Grounded());
        }

        private void ApplyGravity()
        {
            float previousY = _ctx.CurrentMovement.y;
            float newY      = previousY + (_ctx.Gravity * 2.5f * Time.deltaTime);
            newY = Mathf.Clamp(newY, -50f, 50f);

            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, newY, _ctx.CurrentMovement.z);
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

        private void HandleAirMovement()
        {
            float airControl = 0.6f;

            float inputX = _ctx.CurrentMovementInput.x;
            float inputY = _ctx.CurrentMovementInput.y;

            float targetSpeed                    = _ctx.MoveSpeed;
            if(_ctx.IsSprintPressed) targetSpeed = _ctx.SprintSpeed;

            Vector3 moveDir = (_ctx.transform.forward * inputY) + (_ctx.transform.right * inputX);

            if(moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            Vector3 currentHorizontal = new Vector3(_ctx.CurrentMovement.x, 0, _ctx.CurrentMovement.z);

            Vector3 targetHorizontal = moveDir * (targetSpeed * airControl);

            Vector3 newHorizontal = Vector3.MoveTowards(currentHorizontal, targetHorizontal, 15f * Time.deltaTime);

            _ctx.CurrentMovement = new Vector3(newHorizontal.x, _ctx.CurrentMovement.y, newHorizontal.z);

            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);
        }

        private void UpdateAnimator()
        {
            _ctx.Animator.SetFloat(_ctx.AnimIDVerticalVelocity, _ctx.CurrentMovement.y);

            // Havada strafe animasyonu yoksa (blend tree) buraları güncellemek gerekmeyebilir
            // ama iniş anında ayakların doğru durması için inputları besleyebiliriz.
        }
    }
}
