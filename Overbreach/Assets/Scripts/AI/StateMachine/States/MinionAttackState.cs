using Character;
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
            if(_ctx.CurrentTarget == null)
            {
                SwitchState(_factory.Move());
                return;
            }

            var targetHealth = _ctx.CurrentTarget.GetComponentInParent<HealthController>();
            if(targetHealth == null || targetHealth.IsDead)
            {
                _ctx.CurrentTarget = null;
                SwitchState(_factory.Move());
                return;
            }
            
            if (_ctx.RealtimeView.isOwnedLocallySelf)
                _ctx.MinionSync.TargetEntityID = targetHealth.EntityID;

            float distanceToSurface = GetSolidDistanceToTarget(_ctx.transform, _ctx.CurrentTarget);

            if(distanceToSurface > _ctx.AttackRange + 0.5f)
            {
                SwitchState(_factory.Move());
                return;
            }

            Vector3 lookDir = _ctx.CurrentTarget.position - _ctx.transform.position;
            lookDir.y = 0;
            if(lookDir != Vector3.zero)
            {
                _ctx.transform.rotation = Quaternion.Slerp(_ctx.transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 12f);
            }
        }

        private float GetSolidDistanceToTarget(Transform me, Transform target)
        {
            var      colliders     = target.GetComponentsInChildren<Collider>();
            Collider solidCollider = null;

            foreach(var col in colliders)
            {
                if(!col.isTrigger)
                {
                    solidCollider = col;
                    break;
                }
            }

            if(solidCollider != null)
            {
                Vector3 closestPoint = solidCollider.ClosestPoint(me.position);
                closestPoint.y = me.position.y;
                return Vector3.Distance(me.position, closestPoint);
            }

            return Vector3.Distance(me.position, target.position);
        }

        public override void ExitState()
        {
            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
                _ctx.Agent.isStopped = false;

            _ctx.MinionCombat.StopAttack();
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
