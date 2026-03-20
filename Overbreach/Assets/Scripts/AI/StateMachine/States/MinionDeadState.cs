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
            _ctx.MinionSync.SetState(MinionStateEnum.Dead);

            var col                     = _ctx.GetComponent<Collider>();
            if(col != null) col.enabled = false;

            // Cesedin diğer minyonları engellememesi için Agent tamamen kapatılır
            if(_ctx.Agent.isActiveAndEnabled) _ctx.Agent.enabled = false;

            if(_ctx.RealtimeView.isOwnedLocallySelf)
                ReturnToPoolDelayAsync().Forget();
        }

        private async UniTaskVoid ReturnToPoolDelayAsync()
        {
            await UniTask.Delay(3000);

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
