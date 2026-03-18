using Character;
using UnityEngine;
using Enums;
using Interfaces;

namespace AI.StateMachine.States
{
    public class MinionMoveState : MinionState
    {
        private readonly Collider[] _nearbyTargets = new Collider[15];
        private Collider            _currentTargetCollider;

        private          Vector3 _lastDestination;
        private readonly float   _destinationUpdateThreshold = 0.5f;

        public MinionMoveState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.SyncComp.SetState(MinionStateEnum.Walking);

            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
            {
                _ctx.Agent.isStopped = false;
                _lastDestination     = Vector3.positiveInfinity;
                _ctx.Agent.ResetPath();
            }

            if(_ctx.CurrentTarget == null)
            {
                RecalculateNextWaypoint();
            }
        }

        public override void UpdateState()
        {
            FindTarget();

            if(_ctx.CurrentTarget != null)
            {
                float distanceToSurface = GetDistanceToTargetCached();

                if(distanceToSurface <= _ctx.Stats.AttackRange)
                {
                    SwitchState(_factory.Attack());
                    return;
                }

                if(Vector3.Distance(_ctx.transform.position, _ctx.LeashAnchor) > _ctx.Stats.MaxChaseDistance)
                {
                    _ctx.CurrentTarget = null;
                    _currentTargetCollider = null;
                    RecalculateNextWaypoint();
                }
                else
                {
                    MoveTowards(_ctx.CurrentTarget.position);
                }
            }
            else
            {
                MoveAlongWaypoints();
            }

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

        // Önbellekteki asıl (Solid) collider ile kesin mesafe ölçümü
        private float GetDistanceToTargetCached()
        {
            if (_currentTargetCollider != null)
            {
                Vector3 closestPoint = _currentTargetCollider.ClosestPoint(_ctx.transform.position);
                closestPoint.y = _ctx.transform.position.y;
                return Vector3.Distance(_ctx.transform.position, closestPoint);
            }
            
            return Vector3.Distance(_ctx.transform.position, _ctx.CurrentTarget.position);
        }

        private void FindTarget()
        {
            if(_ctx.CurrentTarget != null)
            {
                if (_ctx.CurrentTarget.gameObject == null)
                {
                    _ctx.CurrentTarget = null;
                    _currentTargetCollider = null;
                    RecalculateNextWaypoint();
                    return;
                }

                var health = _ctx.CurrentTarget.GetComponentInParent<HealthController>();
                if(health == null || health.IsDead || Vector3.Distance(_ctx.transform.position, _ctx.CurrentTarget.position) > _ctx.Stats.DetectionRadius)
                {
                    _ctx.CurrentTarget = null;
                    _currentTargetCollider = null;
                    RecalculateNextWaypoint();
                    return;
                }
                return; 
            }

            // KRİTİK: QueryTriggerInteraction.Ignore ile devasa görünmez alanları (Trigger) yoksayıyoruz!
            int       hitCount    = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.Stats.DetectionRadius, _nearbyTargets, _ctx.TargetLayer, QueryTriggerInteraction.Ignore);
            float     closestDist = Mathf.Infinity;
            Transform bestTarget  = null;
            Collider  bestCollider = null;
            Team      myTeam      = _ctx.SyncComp.Team;

            for(int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _nearbyTargets[i];
                if(hitCollider.gameObject == _ctx.gameObject || hitCollider.isTrigger) continue; // Fazladan güvenlik

                ITeamable targetTeamable = hitCollider.GetComponentInParent<ITeamable>();

                if(targetTeamable != null && targetTeamable.Team != Team.Neutral && targetTeamable.Team != myTeam)
                {
                    var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                    if(targetHealth != null && !targetHealth.IsDead)
                    {
                        float dist = Vector3.Distance(_ctx.transform.position, hitCollider.transform.position);
                        if(dist < closestDist)
                        {
                            closestDist  = dist;
                            bestTarget   = hitCollider.transform;
                            bestCollider = hitCollider;
                        }
                    }
                }
            }
            
            _ctx.CurrentTarget     = bestTarget;
            _currentTargetCollider = bestCollider;
        }

        private void RecalculateNextWaypoint()
        {
            if(_ctx.WaypointService == null) return;

            int count = _ctx.WaypointService.GetWaypointCount(_ctx.SyncComp.CurrentLane);
            if(count == 0) return;

            int step     = _ctx.SyncComp.Team == Team.Red ? -1 : 1;
            int oldIndex = _ctx.CurrentWaypointIndex;

            float minDistance  = float.MaxValue;
            int   closestIndex = oldIndex;

            for(int i = 0; i < count; i++)
            {
                Vector3? wp = _ctx.WaypointService.GetWaypoint(_ctx.SyncComp.CurrentLane, i);
                if(wp.HasValue)
                {
                    float dist = Vector3.Distance(_ctx.transform.position, wp.Value);
                    if(dist < minDistance)
                    {
                        minDistance  = dist;
                        closestIndex = i;
                    }
                }
            }

            Vector3? closestWp = _ctx.WaypointService.GetWaypoint(_ctx.SyncComp.CurrentLane, closestIndex);
            Vector3? nextWp    = _ctx.WaypointService.GetWaypoint(_ctx.SyncComp.CurrentLane, closestIndex + step);

            int finalIndex = closestIndex;

            if(closestWp.HasValue && nextWp.HasValue)
            {
                Vector3 flatCurrent = closestWp.Value;
                flatCurrent.y = 0;
                Vector3 flatNext = nextWp.Value;
                flatNext.y = 0;
                Vector3 flatMe = _ctx.transform.position;
                flatMe.y = 0;

                Vector3 dirToNext = (flatNext - flatCurrent).normalized;
                Vector3 dirToMe   = (flatMe - flatCurrent).normalized;

                if(Vector3.Dot(dirToNext, dirToMe) > 0)
                {
                    finalIndex = closestIndex + step;
                    if(finalIndex >= count) finalIndex = count - 1;
                    if(finalIndex < 0) finalIndex      = 0;
                }
            }

            _ctx.CurrentWaypointIndex = finalIndex;
            _lastDestination          = Vector3.positiveInfinity;
        }

        private void MoveTowards(Vector3 targetPosition)
        {
            if(!_ctx.Agent.isActiveAndEnabled || !_ctx.Agent.isOnNavMesh) return;

            bool needsNewPath = !_ctx.Agent.hasPath && !_ctx.Agent.pathPending;
            bool targetMoved = Vector3.SqrMagnitude(_lastDestination - targetPosition) > (_destinationUpdateThreshold * _destinationUpdateThreshold);

            if(needsNewPath || targetMoved)
            {
                _ctx.Agent.SetDestination(targetPosition);
                _lastDestination = targetPosition;
            }

            if (_ctx.Agent.isStopped) _ctx.Agent.isStopped = false;

            _ctx.Agent.speed = _ctx.Stats.MoveSpeed.Value;
        }

        private void MoveAlongWaypoints()
        {
            if(_ctx.WaypointService == null) return;

            _ctx.LeashAnchor = _ctx.transform.position;

            int      step           = _ctx.SyncComp.Team == Team.Red ? -1 : 1;
            Vector3? targetWaypoint = _ctx.WaypointService.GetWaypoint(_ctx.SyncComp.CurrentLane, _ctx.CurrentWaypointIndex);

            if(targetWaypoint.HasValue)
            {
                Vector3 desiredPosition = targetWaypoint.Value;

                float flatDistance = Vector2.Distance(
                    new Vector2(_ctx.transform.position.x, _ctx.transform.position.z), 
                    new Vector2(desiredPosition.x, desiredPosition.z)
                );

                if(flatDistance < _ctx.WaypointThreshold)
                {
                    bool isLastNode = (step == 1 && _ctx.WaypointService.IsLastWaypoint(_ctx.SyncComp.CurrentLane, _ctx.CurrentWaypointIndex)) ||
                                      (step == -1 && _ctx.CurrentWaypointIndex == 0);

                    if(isLastNode)
                    {
                        SwitchState(_factory.Idle());
                        return;
                    }

                    _ctx.CurrentWaypointIndex += step;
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