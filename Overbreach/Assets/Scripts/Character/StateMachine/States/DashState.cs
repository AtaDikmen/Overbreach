using Enums;
using UnityEngine;

namespace Character.StateMachine.States
{
    public class DashState : CharacterState
    {
        private float   _dashDuration;
        private float   _dashSpeed;
        private float   _timePassed;
        private Vector3 _dashDirection;

        public DashState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            // 1. Karakterin atılma istatistiklerini Combat sisteminden al
            _dashDuration = _ctx.Core.CombatSystem != null ? _ctx.Core.CombatSystem.DashDuration : 0.2f;
            _dashSpeed    = _ctx.Core.CombatSystem != null ? _ctx.Core.CombatSystem.DashSpeed : 25f;

            _timePassed = 0f;

            // HER ZAMAN doğrudan karakterin baktığı yöne (forward) atılsın
            _dashDirection = _ctx.transform.forward;

            // 2. I-Frame Başlat
            if(_ctx.Core.CombatSystem != null)
                _ctx.Core.CombatSystem.SetInvulnerability(true);

            _ctx.Core.VfxManager.BroadcastVfx(VfxType.Skill_Dash, _ctx.transform.position, Quaternion.identity);
            _ctx.Core.NetworkAudio.BroadcastPlaySound(SoundType.Sfx_Dash, _ctx.transform.position, _ctx.Core.HealthController.EntityID);
        }

        public override void UpdateState()
        {
            if(_ctx.Controller == null || !_ctx.Controller.enabled) return;

            // Atılma hareketini uygula (Sadece X ve Z ekseninde, Y eksenini sabit tutarak yere paralel atılma)
            Vector3 moveVector = _dashDirection * _dashSpeed;
            _ctx.CurrentMovement = new Vector3(moveVector.x, 0f, moveVector.z);

            float step = Mathf.Min(Time.deltaTime, _dashDuration - _timePassed);
            _ctx.Controller.Move(_ctx.CurrentMovement * step);

            _timePassed += step;

            CheckSwitchStates();
        }

        public override void ExitState()
        {
            // Atılma bitti, I-Frame'i kapat
            if(_ctx.Core.CombatSystem != null)
                _ctx.Core.CombatSystem.SetInvulnerability(false);

            // İvmeyi sıfırla ki atılma sonrası karakter kaymasın
            _ctx.CurrentMovement = Vector3.zero;
        }

        public override void CheckSwitchStates()
        {
            // Süre dolduğunda karaktere havada mı yerde mi olduğuna göre state değiştir
            if(_timePassed >= _dashDuration)
            {
                if(_ctx.Controller.isGrounded)
                    SwitchState(_factory.Grounded());
                else
                    SwitchState(_factory.Air());
            }
        }
    }
}
