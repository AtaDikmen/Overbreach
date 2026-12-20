using Enums;
using UnityEngine;
using UnityEngine.AI;

namespace AI.StateMachine.States
{
    public class MinionMoveState : MinionState
    {
        private          Vector3 _lastDestination;
        private readonly float   _destinationUpdateThreshold = 0.5f;

        // --- NavMesh Spam Koruması & Force Update ---
        private       float _pathUpdateTimer     = 0f;
        private       float _forceUpdateTimer    = 0f;
        private const float PATH_UPDATE_INTERVAL = 0.25f;

        public MinionMoveState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.MinionSync.SetState(MinionStateEnum.Walking);
            _pathUpdateTimer  = PATH_UPDATE_INTERVAL;
            _forceUpdateTimer = 1.0f;

            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
            {
                _ctx.Agent.isStopped = false;
                _lastDestination     = Vector3.positiveInfinity;
                _ctx.Agent.ResetPath();
            }

            ResetProgress();
            if(_ctx.CurrentTarget == null)
            {
                ScheduleFirstScan();
                RecalculateNextWaypoint();
            }
        }

        public override void UpdateState()
        {
            var targeting = _ctx.Targeting;
            if(targeting.TryEngagePlayer())
            {
                SwitchState(_factory.Attack());
                return;
            }
            if(targeting.Valid && OutsideLeash && targeting.Distance > _ctx.AttackRange)
            {
                ResumeLane();
                _pathUpdateTimer = PATH_UPDATE_INTERVAL;
            }
            if(targeting.TargetId != 0 && (!targeting.Valid || targeting.Distance > _ctx.DetectionRadius))
            {
                targeting.Clear();
                RecalculateNextWaypoint();
                ResetProgress();
            }

            if(targeting.TargetId == 0 && IsScanDue() && targeting.Scan()) ResetProgress();

            targeting.RefreshPriority();
            targeting.RefreshSlots();
            if(targeting.Valid)
            {
                targeting.TryRetreat();
                var goal = targeting.Approach(out bool ready);
                if(ready)
                {
                    SwitchState(_factory.Attack());
                    return;
                }
                if(!_ctx.MinionCombat.TryDash(goal)) MoveTowards(goal);
            }
            else MoveAlongWaypoints();

            HandleSmoothRotation();
        }

        public override void ExitState()
        {
            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
                _ctx.Agent.isStopped = true;
        }

        public override void CheckSwitchStates()
        {
        }

        private void MoveTowards(Vector3 targetPosition)
        {
            if(!_ctx.Agent.isActiveAndEnabled || !_ctx.Agent.isOnNavMesh) return;

            if(!ResolvePath(ref targetPosition)) return;
            _pathUpdateTimer  += Time.deltaTime;
            _forceUpdateTimer += Time.deltaTime;

            bool targetMoved  = Vector3.SqrMagnitude(_lastDestination - targetPosition) > (_destinationUpdateThreshold * _destinationUpdateThreshold);
            bool needsNewPath = !_ctx.Agent.hasPath && !_ctx.Agent.pathPending;

            //Ajanın yolu fiziksel bir engelden dolayı "Kısmi" (Partial) kaldıysa tazelemek şart.
            bool isPathStale = _ctx.Agent.pathStatus is NavMeshPathStatus.PathPartial or NavMeshPathStatus.PathInvalid;

            // Eğer minyon sıkıştıysa ve yukarıdaki bool'lar sahte pozitif üretiyorsa, her 1 saniyede bir kesin güncelle!
            bool forceUpdate = _forceUpdateTimer >= 1.0f;

            if((needsNewPath || targetMoved || isPathStale || forceUpdate) && _pathUpdateTimer >= PATH_UPDATE_INTERVAL)
            {
                _pathUpdateTimer  = 0f;
                _forceUpdateTimer = 0f;

                Vector3 finalDest = targetPosition;

                if(NavMesh.SamplePosition(targetPosition, out NavMeshHit hit, 5f, _ctx.Agent.areaMask))
                {
                    finalDest = hit.position;
                }

                _ctx.Agent.SetDestination(finalDest);
                _lastDestination = targetPosition;
            }

            if(_ctx.Agent.isStopped) _ctx.Agent.isStopped = false;

            _ctx.Agent.speed = _ctx.Stats.MoveSpeed.Value;
        }

        private void MoveAlongWaypoints()
        {
            if(_ctx.WaypointService == null) return;

            _ctx.LeashAnchor = _ctx.transform.position;

            int      step           = _ctx.MinionSync.Team == Team.Red ? -1 : 1;
            Vector3? targetWaypoint = _ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, _ctx.CurrentWaypointIndex);

            if(targetWaypoint.HasValue)
            {
                Vector3 desiredPosition = targetWaypoint.Value;

                float flatDistance = Vector2.Distance(
                    new Vector2(_ctx.transform.position.x, _ctx.transform.position.z),
                    new Vector2(desiredPosition.x, desiredPosition.z)
                );

                if(flatDistance < _ctx.WaypointThreshold)
                {
                    bool isLastNode = (step == 1 && _ctx.WaypointService.IsLastWaypoint(_ctx.MinionSync.CurrentLane, _ctx.CurrentWaypointIndex)) ||
                                      (step == -1 && _ctx.CurrentWaypointIndex == 0);

                    if(isLastNode)
                    {
                        SwitchState(_factory.Idle());
                        return;
                    }

                    _ctx.CurrentWaypointIndex += step;
                    desiredPosition           =  _ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, _ctx.CurrentWaypointIndex) ?? desiredPosition;
                    _lastDestination          =  Vector3.positiveInfinity;
                }

                MoveTowards(desiredPosition);
            }
        }

        private void HandleSmoothRotation()
        {
            if(!_ctx.Agent.isActiveAndEnabled) return;

            Vector3 lookDir = _ctx.Agent.desiredVelocity;

            if(_ctx.CurrentTarget != null)
                lookDir = _ctx.CurrentTarget.position - _ctx.transform.position;

            lookDir.y = 0;
            if(lookDir.sqrMagnitude > 0.01f)
                _ctx.transform.rotation = Quaternion.Slerp(_ctx.transform.rotation, Quaternion.LookRotation(lookDir.normalized), Time.deltaTime * 12f);
        }
    }
}
