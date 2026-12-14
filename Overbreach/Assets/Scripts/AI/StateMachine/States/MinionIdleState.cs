using Enums;
using UnityEngine;

namespace AI.StateMachine.States
{
    public class MinionIdleState : MinionState
    {
        private       float _scanTimer;
        private const float SCAN_INTERVAL = 0.5f;

        public MinionIdleState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.MinionSync.SetState(MinionStateEnum.Idle);
            _scanTimer = 0f;
        }

        public override void UpdateState()
        {
            if(!_ctx.RealtimeView.isOwnedLocallySelf) return;

            if(_ctx.Targeting.TryEngagePlayer())
            {
                SwitchState(_factory.Attack());
                return;
            }
            _scanTimer += Time.deltaTime;
            if(!(_scanTimer >= SCAN_INTERVAL))
                return;

            _scanTimer = 0f;
            if(_ctx.Targeting.Scan()) SwitchState(_factory.Move());
        }

        public override void ExitState()
        {
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
