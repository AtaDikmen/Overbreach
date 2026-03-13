using UnityEngine;
using Enums;
using Cysharp.Threading.Tasks;

namespace AI.StateMachine.States
{
    public class MinionDeadState : MinionState
    {
        public MinionDeadState(MinionAIBrain currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.Velocity = Vector3.zero;
            _ctx.SyncComp.SetState(MinionStateEnum.Dead);

            var col = _ctx.GetComponent<Collider>();
            col.enabled = false;
            var rb = _ctx.Rb;
            rb.useGravity = false;

            if(_ctx.RealtimeView.isOwnedLocallySelf)
                ReturnToPoolDelayAsync().Forget();
        }

        private async UniTaskVoid ReturnToPoolDelayAsync()
        {
            // Ölüm animasyonu için 3 saniye bekle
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
            var rb = _ctx.Rb;
            rb.useGravity = true;
        }
        public override void CheckSwitchStates()
        {
        }
    }
}
