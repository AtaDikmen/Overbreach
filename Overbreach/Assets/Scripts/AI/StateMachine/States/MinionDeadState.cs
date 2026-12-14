using Classes;
using UnityEngine;
using Enums;
using Cysharp.Threading.Tasks;

namespace AI.StateMachine.States
{
    public class MinionDeadState : MinionState
    {
        public MinionDeadState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.Targeting.Reset();
            _ctx.MinionSync.SetState(MinionStateEnum.Dead);

            var col                     = _ctx.GetComponent<Collider>();
            if(col != null) col.enabled = false;

            if(_ctx.Agent.isActiveAndEnabled) _ctx.Agent.enabled = false;

            if(_ctx.RealtimeView.isOwnedLocallySelf)
            {
                GameplayEvents.OnMinionDied?.Invoke(_ctx.MinionSync.Team, _ctx.transform.position, _ctx.RewardGold, _ctx.RewardXP);
                ReturnToPoolDelayAsync().Forget();
            }
        }

        private async UniTaskVoid ReturnToPoolDelayAsync()
        {
            if(await UniTask.Delay(3000, cancellationToken: _ctx.destroyCancellationToken).SuppressCancellationThrow()) return;
            if(!_ctx.MinionSync.IsActive || _ctx.MinionSync.CurrentStateEnum != MinionStateEnum.Dead) return;

            var pool = Object.FindAnyObjectByType<MinionPool>();
            if(pool != null)
            {
                var combat = _ctx.GetComponent<MinionCombat>();
                if(combat != null) pool.ReturnToPool(_ctx.gameObject, combat.MinionType);
            }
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
