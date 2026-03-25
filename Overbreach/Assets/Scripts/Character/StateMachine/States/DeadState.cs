using Enums;
using UnityEngine;

namespace Character.StateMachine.States
{
    public class DeadState : CharacterState
    {
        private readonly static int Die     = Animator.StringToHash("Die");
        private readonly static int Respawn = Animator.StringToHash("Respawn");

        public DeadState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            if(_ctx.Core.RealtimeView.isOwnedLocallySelf)
                _ctx.Core.Narrator.QueueAnnouncement(SoundType.Narrator_OnDeath);
            _ctx.Animator.SetTrigger(Die);
            _ctx.CurrentMovement = Vector3.zero;
            _ctx.Core.CombatSystem.CancelAllActions();
        }

        public override void UpdateState()
        {
        }

        public override void ExitState()
        {
            _ctx.Animator.SetTrigger(Respawn);
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
