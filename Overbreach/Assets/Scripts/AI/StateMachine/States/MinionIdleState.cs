using Character;
using Enums;
using Interfaces;
using UnityEngine;

namespace AI.StateMachine.States
{
    public class MinionIdleState : MinionState
    {
        private readonly Collider[] _nearbyTargets = new Collider[10];
        private          float      _scanTimer;
        private const    float      SCAN_INTERVAL = 0.5f;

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

            _scanTimer += Time.deltaTime;
            if(!(_scanTimer >= SCAN_INTERVAL))
                return;

            _scanTimer = 0f;
            CheckForEnemies();
        }

        private void CheckForEnemies()
        {
            int hitCount = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.DetectionRadius, _nearbyTargets, _ctx.TargetLayer, QueryTriggerInteraction.Ignore);
            var myTeam   = _ctx.MinionSync.Team;

            for(int i = 0; i < hitCount; i++)
            {
                var hitCollider = _nearbyTargets[i];
                if(hitCollider.isTrigger || hitCollider.gameObject == _ctx.gameObject) continue;

                var targetTeamable = hitCollider.GetComponentInParent<ITeamable>();
                if(targetTeamable != null && targetTeamable.Team != Team.Neutral && targetTeamable.Team != myTeam)
                {
                    var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                    if(targetHealth != null && !targetHealth.IsDead)
                    {
                        SwitchState(_factory.Move());
                        return;
                    }
                }
            }
        }

        public override void ExitState()
        {
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
