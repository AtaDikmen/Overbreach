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
                SwitchState(_factory.Grounded());
        }

        private void ApplyGravity()
        {
            // Eğer karakter aşağı düşüyorsa yerçekimini çok hafif artırırız (Daha tok bir düşüş için)
            // Zıplarken (y > 0) ise 1.0f oranında yerçekimi yer. Bu sayede fizik tutarlı olur.
            float fallMultiplier = _ctx.CurrentMovement.y < 0 ? 1.5f : 1.0f;

            float previousY = _ctx.CurrentMovement.y;
            float newY      = previousY + (_ctx.Gravity * fallMultiplier * Time.deltaTime);
            newY = Mathf.Clamp(newY, -50f, 50f);

            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, newY, _ctx.CurrentMovement.z);
        }

        private void HandleAirMovement()
        {
            float airControl = 0.6f;
            var   inputDir   = _ctx.EffectiveInput;

            // Havadayken de IsMoving durumunu güncelle ki inerken doğru blend'i yapsın
            _ctx.Animator.SetBool(_ctx.AnimIDIsMoving, inputDir.sqrMagnitude > 0.01f);

            var moveDir = (_ctx.transform.forward * inputDir.y) + (_ctx.transform.right * inputDir.x);
            if(moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            float targetSpeed       = _ctx.MoveSpeed;
            var   currentHorizontal = new Vector3(_ctx.CurrentMovement.x, 0, _ctx.CurrentMovement.z);
            var   targetHorizontal  = moveDir * (targetSpeed * airControl);

            var newHorizontal = Vector3.MoveTowards(currentHorizontal, targetHorizontal, 15f * Time.deltaTime);
            _ctx.CurrentMovement = new Vector3(newHorizontal.x, _ctx.CurrentMovement.y, newHorizontal.z);

            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);
        }

        private void UpdateAnimator()
        {
            _ctx.Animator.SetFloat(_ctx.AnimIDVerticalVelocity, _ctx.CurrentMovement.y);
        }
    }
}
