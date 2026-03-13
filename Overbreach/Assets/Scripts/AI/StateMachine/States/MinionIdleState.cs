using Enums;
using UnityEngine;

namespace AI.StateMachine.States
{
    public class MinionIdleState : MinionState
    {
        public MinionIdleState(MinionAIBrain currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.Velocity = Vector3.zero;
            _ctx.SyncComp.SetState(MinionStateEnum.Idle);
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
