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
        private bool                 _rocket;

        public DashState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            // 1. Karakterin atılma istatistiklerini Combat sisteminden al
            _dashDuration = _ctx.Core.CombatSystem != null ? _ctx.Core.CombatSystem.DashDuration : 0.2f;
            _dashSpeed    = _ctx.Core.CombatSystem != null ? _ctx.Core.CombatSystem.DashSpeed : 25f;

            _timePassed = 0f;
            _rocket     = _ctx.Core.CombatSystem is Combat.EngineerCombat;
            _rush       = _ctx.Core.CombatSystem is Combat.WarriorCombat { HasBattleRush: true } warrior ? warrior : null;
            if(_rush) _rush.BeginRush();

            _dashDirection = _ctx.transform.forward;
            var input = _ctx.EffectiveInput;
            if((_rush || _ctx.Core.CombatSystem is Combat.DruidCombat or Combat.EngineerCombat or Combat.ArcherCombat or Combat.MageCombat) && input.sqrMagnitude > 0.01f)
                _dashDirection = (_ctx.transform.forward * input.y + _ctx.transform.right * input.x).normalized;

            // 2. I-Frame Başlat
            if(_ctx.Core.CombatSystem != null)
                _ctx.Core.CombatSystem.SetInvulnerability(true);

            if(_ctx.Core.CombatSystem is Combat.ArcherCombat archer)
                archer.BeginRoll(_dashDirection);
            else if(_ctx.Core.CombatSystem is Combat.MageCombat)
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.MageLeap, _ctx.transform.position, Quaternion.identity,
                    _ctx.Core.HealthController.EntityID, Vector3.one * _dashDuration);
            else if(_ctx.Core.CombatSystem is Combat.DruidCombat)
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.LeafStorm, _ctx.transform.position, Quaternion.identity,
                    _ctx.Core.HealthController.EntityID);
            else if(_ctx.Core.CombatSystem is Combat.NecromancerCombat)
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.GhostStep, _ctx.transform.position, Quaternion.identity,
                    _ctx.Core.HealthController.EntityID);
            else if(_rocket)
            {
                _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, false);
                _ctx.PulseCamera(.8f);
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.RocketBoots, _ctx.transform.position, Quaternion.identity,
                    _ctx.Core.HealthController.EntityID);
                if(_ctx.Controller.isGrounded) RocketPulse();
            }
            else if(_ctx.Core.CombatSystem is not Combat.PaladinCombat)
                _ctx.Core.VfxManager.BroadcastVfx(VfxType.Skill_Dash, _ctx.transform.position, Quaternion.identity);
            _ctx.Core.NetworkAudio.BroadcastPlaySound(_rocket ? SoundType.Sfx_RocketBoots : SoundType.Sfx_Dash, _ctx.transform.position, _ctx.Core.HealthController.EntityID);
        }

        private void RocketPulse()
        {
            var feet = _ctx.Controller.bounds.center - Vector3.up * _ctx.Controller.bounds.extents.y;
            _ctx.Core.VfxManager.BroadcastVfx(VfxType.JetPulse, feet, Quaternion.identity);
        }

        private static Vector3 RocketStep(Vector3 direction, float distance, float a, float b)
        {
            // Integrate over the actual frame, including the last partial step.
            static float Travel(float t) => t * (1.46f - .46f * t);
            static float Height(float t) => 11f * t * (1f - t);
            return direction * (distance * (Travel(b) - Travel(a))) + Vector3.up * (Height(b) - Height(a));
        }

        public override void UpdateState()
        {
            if(_ctx.Controller == null || !_ctx.Controller.enabled) return;

            Vector3 moveVector = _dashDirection * _dashSpeed;
            _ctx.CurrentMovement = new Vector3(moveVector.x, 0f, moveVector.z);

            float step         = Mathf.Min(Time.deltaTime, _dashDuration - _timePassed);
            var   from         = _ctx.transform.position;
            var   displacement = _ctx.CurrentMovement * step;
            if(_ctx.Core.CombatSystem is Combat.ArcherCombat && _dashDuration > 0)
            {
                float a = _timePassed / _dashDuration;
                float b = (_timePassed + step) / _dashDuration;
                // Ease through the tuck while keeping the original travel distance.
                displacement *= .55f + .45f * (3f * (a + b) - 2f * (a * a + a * b + b * b));
            }
            if(_ctx.Core.CombatSystem is Combat.MageCombat && _dashDuration > 0)
            {
                float a = _timePassed / _dashDuration;
                float b = (_timePassed + step) / _dashDuration;
                displacement.y = 6.6f * (b - a) * (1f - a - b);
                if(b >= 1f) displacement.y -= _ctx.Controller.skinWidth;
                _ctx.Animator.SetFloat(_ctx.AnimIDVerticalVelocity, 6.6f * (1f - 2f * b) / _dashDuration);
            }
            if(_rocket && _dashDuration > 0)
            {
                float a     = _timePassed / _dashDuration;
                float b     = (_timePassed + step) / _dashDuration;
                var   input = _ctx.EffectiveInput;
                if(input.sqrMagnitude > .01f)
                {
                    var aim = (_ctx.transform.forward * input.y + _ctx.transform.right * input.x).normalized;
                    _dashDirection = Vector3.RotateTowards(_dashDirection, aim, 3.6f * step, 0f);
                }
                displacement = RocketStep(_dashDirection, _dashSpeed * _dashDuration, a, b);
                if(b >= 1f) displacement.y -= _ctx.Controller.skinWidth;
                _ctx.Animator.SetFloat(_ctx.AnimIDVerticalVelocity, 11f * (1f - 2f * b) / _dashDuration);
            }
            _ctx.Controller.Move(displacement);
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
                else if(_ctx.Core.CombatSystem is Combat.DruidCombat druid)
                    druid.FinishLeafStorm();
                else if(_ctx.Core.CombatSystem is Combat.NecromancerCombat necromancer)
                    necromancer.FinishGhostStep();
                if(_ctx.Controller.isGrounded)
                {
                    if(_rocket)
                    {
                        RocketPulse();
                        _ctx.PulseCamera(.5f);
                    }
                    SwitchState(_factory.Grounded());
                }
                else
                {
                    SwitchState(_factory.Air());
                    if(_ctx.Core.CombatSystem is Combat.EngineerCombat engineer)
                    {
                        _ctx.CurrentMovement = _dashDirection * _ctx.MoveSpeed + Vector3.down * 8f;
                        engineer.WaitForLanding();
                    }
                }
            }
        }
    }
}
