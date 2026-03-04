using UnityEngine;

namespace Character.StateMachine.States
{
    public class JumpState : CharacterState
    {
        public JumpState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory) { }

        public override void EnterState()
        {
            HandleJump();
        }

        public override void UpdateState()
        {
            CheckSwitchStates();
            ApplyAirPhysics(); 
        }

        public override void ExitState() { }

        public override void CheckSwitchStates()
        {
            if (!_ctx.Controller.isGrounded)
                SwitchState(_factory.Air());
        }

        private void HandleJump()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, false);
            _ctx.Animator.SetTrigger(_ctx.AnimIDJump); // "JumpBegin" oynar

            float jumpVelocity = Mathf.Sqrt(_ctx.JumpHeight * -2f * _ctx.Gravity);
            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, jumpVelocity, _ctx.CurrentMovement.z);
        }

        private void ApplyAirPhysics()
        {
            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, _ctx.CurrentMovement.y + (_ctx.Gravity * Time.deltaTime), _ctx.CurrentMovement.z);
            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);
        }
    }
}
