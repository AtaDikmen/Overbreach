using Enums;
using UnityEngine;

namespace Character.StateMachine.States
{
    public class DashState : CharacterState
    {
        private float                _dashDuration;
        private float                _dashSpeed;
        private float                _timePassed;
        private Vector3              _dashDirection;
        private Combat.WarriorCombat _rush;

        public DashState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            // 1. Karakterin atılma istatistiklerini Combat sisteminden al
            _dashDuration = _ctx.Core.CombatSystem != null ? _ctx.Core.CombatSystem.DashDuration : 0.2f;
            _dashSpeed    = _ctx.Core.CombatSystem != null ? _ctx.Core.CombatSystem.DashSpeed : 25f;

            _timePassed = 0f;
            _rush       = _ctx.Core.CombatSystem is Combat.WarriorCombat { HasBattleRush: true } warrior ? warrior : null;
            if(_rush) _rush.BeginRush();

            _dashDirection = _ctx.transform.forward;
            var input = _ctx.EffectiveInput;
            if((_rush || _ctx.Core.CombatSystem is Combat.DruidCombat) && input.sqrMagnitude > 0.01f)
                _dashDirection = (_ctx.transform.forward * input.y + _ctx.transform.right * input.x).normalized;

            // 2. I-Frame Başlat
            if(_ctx.Core.CombatSystem != null)
                _ctx.Core.CombatSystem.SetInvulnerability(true);

            if(_ctx.Core.CombatSystem is Combat.DruidCombat)
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.LeafStorm, _ctx.transform.position, Quaternion.identity,
                    _ctx.Core.HealthController.EntityID);
            else if(_ctx.Core.CombatSystem is Combat.NecromancerCombat)
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.GhostStep, _ctx.transform.position, Quaternion.identity,
                    _ctx.Core.HealthController.EntityID);
            else if(_ctx.Core.CombatSystem is not Combat.PaladinCombat)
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
            var   from = _ctx.transform.position;
            _ctx.Controller.Move(_ctx.CurrentMovement * step);
            if(_rush) _rush.RushStep(from, _ctx.transform.position);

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
                if(_ctx.Core.CombatSystem is Combat.PaladinCombat paladin)
                    paladin.FinishIntervene();
                if(_ctx.Controller.isGrounded)
                    SwitchState(_factory.Grounded());
                else
                    SwitchState(_factory.Air());
            }
        }
    }
}
