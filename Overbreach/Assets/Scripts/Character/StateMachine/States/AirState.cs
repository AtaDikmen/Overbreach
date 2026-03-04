using UnityEngine;

namespace Character.StateMachine.States
{
    public class AirState : CharacterState
    {
        public AirState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, false);
        }

        public override void UpdateState()
        {
            CheckSwitchStates();
            ApplyGravity();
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
            {
                SwitchState(_factory.Grounded());
            }
        }

        private void ApplyGravity()
        {
            float previousY = _ctx.CurrentMovement.y;
            float newY      = previousY + (_ctx.Gravity * 2.0f * Time.deltaTime);
            newY = Mathf.Clamp(newY, -50f, 50f);

            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, newY, _ctx.CurrentMovement.z);
            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);
        }

        private void HandleAirMovement()
        {
            float airControl = 0.5f;

            Vector3 viewDir = Camera.main.transform.forward;
            viewDir.y = 0;
            viewDir.Normalize();
            Vector3 rightDir = Camera.main.transform.right;
            rightDir.y = 0;
            rightDir.Normalize();
            Vector3 targetMove = (viewDir * _ctx.CurrentMovementInput.y + rightDir * _ctx.CurrentMovementInput.x).normalized;

            if(targetMove != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(targetMove);
                _ctx.transform.rotation = Quaternion.Slerp(_ctx.transform.rotation, targetRotation, _ctx.RotationSpeed * airControl * Time.deltaTime);

                float speed = _ctx.RunSpeed * airControl;

                // Y değerini koruyarak sadece X ve Z'ye müdahale et (MoveTowards ile yumuşakça)
                Vector3 currentHorizontal = new Vector3(_ctx.CurrentMovement.x, 0, _ctx.CurrentMovement.z);
                Vector3 targetHorizontal  = new Vector3(targetMove.x * speed, 0, targetMove.z * speed);
                Vector3 newHorizontal     = Vector3.MoveTowards(currentHorizontal, targetHorizontal, 10f * Time.deltaTime);

                _ctx.CurrentMovement = new Vector3(newHorizontal.x, _ctx.CurrentMovement.y, newHorizontal.z);
            }
        }

        private void UpdateAnimator()
        {
            _ctx.Animator.SetFloat(_ctx.AnimIDVerticalVelocity, _ctx.CurrentMovement.y);
        }
    }
}
