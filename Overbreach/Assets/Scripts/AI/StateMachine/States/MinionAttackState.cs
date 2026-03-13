using Character;
using Enums;
using UnityEngine;

namespace AI.StateMachine.States
{
    public class MinionAttackState : MinionState
    {
        public MinionAttackState(MinionAIBrain currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.Velocity          = Vector3.zero;
            _ctx.Rb.linearVelocity = Vector3.zero;
            _ctx.Rb.constraints    = RigidbodyConstraints.FreezeAll;
            _ctx.SyncComp.SetState(MinionStateEnum.Attacking);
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

            // YÜZEYE UZAKLIK KONTROLÜ
            float distanceToSurface = GetDistanceToTarget(_ctx.transform, _ctx.CurrentTarget);

            // Hysteresis: Saldırı menzilinden 0.5f fazla uzaklaşırsa kovalamaya dön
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

        private float GetDistanceToTarget(Transform me, Transform target)
        {
            Collider targetCol = target.GetComponentInChildren<Collider>();
            if(targetCol != null)
            {
                Vector3 closestPoint = targetCol.ClosestPoint(me.position);
                closestPoint.y = me.position.y;
                return Vector3.Distance(me.position, closestPoint);
            }
            return Vector3.Distance(me.position, target.position);
        }

        public override void ExitState()
        {
            _ctx.Rb.constraints    = RigidbodyConstraints.FreezeRotation; // Kilitleri aç
            _ctx.Rb.linearVelocity = Vector3.zero;                        // Eski ivme kalmasın
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
