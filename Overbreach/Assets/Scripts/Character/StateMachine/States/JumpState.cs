using UnityEngine;

namespace Character.StateMachine.States
{
    public class JumpState : CharacterState
    {
        public JumpState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, false);
            
            HandleInitialJump();
        }

        public override void UpdateState()
        {
            CheckSwitchStates();
            ApplyGravity(); // Önce fizik
            UpdateAnimator(); // Sonra animasyon güncellemesi
        }

        public override void ExitState()
        {
            // Çıkarken Grounded olduğunu bildir
            if (_ctx.Controller.isGrounded)
            {
                _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, true);
            }
        }

        public override void CheckSwitchStates()
        {
            // Yere değdiyse Grounded State'e dön
            if (_ctx.Controller.isGrounded)
            {
                SwitchState(_factory.Grounded());
            }
        }

        private void HandleInitialJump()
        {
            // Eğer gerçekten yerdeysek zıpla, havadaysak (düşüyorsak) zıplama gücü verme
            if (_ctx.Controller.isGrounded)
            {
                _ctx.Animator.SetTrigger(_ctx.AnimIDJump);
                
                // Formül: v = sqrt(h * -2 * g)
                float jumpVelocity = Mathf.Sqrt(2f * -2f * _ctx.Gravity);
                _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, jumpVelocity, _ctx.CurrentMovement.z);
            }
        }

        private void ApplyGravity()
        {
            // Air Control (Opsiyonel): Havadayken yön değiştirebilsin mi?
            // Basit tutmak için şu an sadece yerçekimi uyguluyoruz.
            
            float previousY = _ctx.CurrentMovement.y;
            float newY = previousY + (_ctx.Gravity * 2.5f * Time.deltaTime); 
            
            // Limit (Terminal Velocity) eklemek iyidir, sonsuza kadar hızlanmasın
            newY = Mathf.Clamp(newY, -50f, 50f);

            _ctx.CurrentMovement = new Vector3(_ctx.CurrentMovement.x, newY, _ctx.CurrentMovement.z);
            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);
        }

        private void UpdateAnimator()
        {
            _ctx.Animator.SetFloat(_ctx.AnimIDVerticalVelocity, _ctx.CurrentMovement.y);
        }
    }
}