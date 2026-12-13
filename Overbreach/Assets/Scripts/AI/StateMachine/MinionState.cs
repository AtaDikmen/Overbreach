using UnityEngine;

namespace AI.StateMachine
{
    public abstract class MinionState
    {
        protected MinionAICore       _ctx;
        protected MinionStateFactory _factory;

        private const  float ScanInterval = 0.1f;
        private static int   _nextScanSlot;
        private        float _nextScanTime;

        // Spread agents spawned on the same frame across one scan interval.
        protected void ScheduleFirstScan()
        {
            _nextScanTime = Time.time + _nextScanSlot * (ScanInterval / 6);
            _nextScanSlot = (_nextScanSlot + 1) % 6;
        }

        protected bool IsScanDue()
        {
            float now = Time.time;
            if(now < _nextScanTime) return false;
            _nextScanTime = Mathf.Max(_nextScanTime + ScanInterval, now + ScanInterval * 0.5f);
            return true;
        }

        public MinionState(MinionAICore currentContext, MinionStateFactory stateFactory)
        {
            _ctx     = currentContext;
            _factory = stateFactory;
        }

        public abstract void EnterState();
        public abstract void UpdateState();
        public abstract void ExitState();
        public abstract void CheckSwitchStates();

        protected void SwitchState(MinionState newState)
        {
            _ctx.SwitchState(newState);
        }
    }
}
