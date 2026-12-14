using AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using Enums;

namespace AI.StateMachine
{
    public abstract class MinionState
    {
        protected MinionAICore       _ctx;
        protected MinionStateFactory _factory;

        private const  float ScanInterval = 0.1f;
        private static int   _nextScanSlot;
        private        float _nextScanTime;

        private readonly PathProgress _progress = new();
        private          Vector3      _detour;
        private          float        _detourUntil;

        protected void ResetProgress()
        {
            _progress.Reset(_ctx.transform.position, Time.time, _ctx.Targeting.TargetId);
            _detourUntil = 0;
        }

        protected bool ResolvePath(ref Vector3 goal)
        {
            var agent    = _ctx.Agent;
            var position = _ctx.transform.position;
            if(Time.time < _detourUntil)
            {
                goal = _detour;
                return true;
            }

            float distance = Vector3.Distance(position, goal);
            bool  moving   = agent.speed > 0.01f && distance > agent.stoppingDistance + 0.35f;
            switch(_progress.Check(position, Time.time, _ctx.Targeting.TargetId, moving, distance))
            {
                case RecoveryStep.Repath:
                    agent.ResetPath();
                    break;
                case RecoveryStep.Sidestep:
                    var side = Vector3.Cross(Vector3.up, goal - position).normalized * 2f;
                    if(NavMesh.SamplePosition(position + side, out var hit, 1f, agent.areaMask) ||
                       NavMesh.SamplePosition(position - side, out hit, 1f, agent.areaMask))
                    {
                        _detour      = goal = hit.position;
                        _detourUntil = Time.time + 0.75f;
                    }
                    break;
                case RecoveryStep.Abandon:
                    agent.ResetPath();
                    if(_ctx.Targeting.TargetId != 0)
                    {
                        ResumeLane();
                    }
                    else
                    {
                        int step = _ctx.MinionSync.Team == Team.Red ? -1 : 1;
                        int next = _ctx.CurrentWaypointIndex + step;
                        if(_ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, next).HasValue)
                            _ctx.CurrentWaypointIndex = next;
                    }
                    return false;
            }
            return true;
        }

        protected bool OutsideLeash =>
            (_ctx.transform.position - _ctx.LeashAnchor).sqrMagnitude >
            _ctx.MaxChaseDistance * _ctx.MaxChaseDistance;

        // End an out-of-range chase without walking back to its starting point.
        protected void ResumeLane()
        {
            _ctx.Targeting.IgnoreCurrent();
            RecalculateNextWaypoint();
            ResetProgress();
            _nextScanTime = Time.time;
        }

        // Project onto the lane segments so both teams resume in their forward direction.
        protected Vector3 RecalculateNextWaypoint()
        {
            var sync     = _ctx.MinionSync;
            var position = _ctx.transform.position;
            if(!LaneRoute.TryProject(_ctx.WaypointService, sync.CurrentLane, sync.Team, position,
                   out var closest, out int next)) return position;
            _ctx.CurrentWaypointIndex = next;
            return closest;
        }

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
