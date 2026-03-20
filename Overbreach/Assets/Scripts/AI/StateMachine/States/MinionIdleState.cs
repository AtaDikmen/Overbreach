using Enums;

namespace AI.StateMachine.States
{
    public class MinionIdleState : MinionState
    {
        public MinionIdleState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.MinionSync.SetState(MinionStateEnum.Idle);
        }

        public override void UpdateState()
        {
        }
        public override void ExitState()
        {
        }
        public override void CheckSwitchStates()
        {
        }
    }
}
