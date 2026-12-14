using Enums;
using UnityEngine;

namespace AI.StateMachine.States
{
    public class MinionAttackState : MinionState
    {
        public MinionAttackState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.MinionSync.TargetEntityID = _ctx.Targeting.TargetId;
            _ctx.MinionSync.SetState(MinionStateEnum.Attacking);

            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
            {
                _ctx.Agent.isStopped = true;
                _ctx.Agent.velocity  = Vector3.zero;
                _ctx.Agent.ResetPath();
            }
        }

        public override void UpdateState()
        {
            if(!_ctx.Targeting.Valid)
            {
                _ctx.Targeting.Clear();
                SwitchState(_factory.Move());
                return;
            }
            if(_ctx.Targeting.Distance > _ctx.AttackRange + 0.5f || _ctx.Targeting.TryRetreat())
            {
                SwitchState(_factory.Move());
                return;
            }

            Vector3 lookDir = _ctx.Targeting.Facing();
            if(lookDir != Vector3.zero)
            {
                _ctx.transform.rotation = Quaternion.Slerp(_ctx.transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 12f);
            }
        }

        public override void ExitState()
        {
            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
                _ctx.Agent.isStopped = false;

            _ctx.MinionSync.TargetEntityID = 0;
            _ctx.MinionCombat.StopAttack();
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
