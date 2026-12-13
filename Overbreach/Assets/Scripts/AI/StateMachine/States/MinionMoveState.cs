using Character;
using Enums;
using Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace AI.StateMachine.States
{
    public class MinionMoveState : MinionState
    {
        private readonly Collider[] _nearbyTargets = new Collider[15];
        private          Collider   _currentTargetCollider;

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

            if(_ctx.CurrentTarget == null)
            {
                ScheduleFirstScan();
                RecalculateNextWaypoint();
            }
        }

        public override void UpdateState()
        {
            FindTarget();

            if(_ctx.CurrentTarget != null)
            {
                float distanceToSurface = GetDistanceToTargetCached();

                if(distanceToSurface <= _ctx.AttackRange)
                {
                    SwitchState(_factory.Attack());
                    return;
                }

                if(Vector3.Distance(_ctx.transform.position, _ctx.LeashAnchor) > _ctx.MaxChaseDistance)
                {
                    _ctx.CurrentTarget     = null;
                    _currentTargetCollider = null;
                    RecalculateNextWaypoint();
                }
                else
                {
                    var moveDest = _currentTargetCollider != null
                        ? _currentTargetCollider.ClosestPoint(_ctx.transform.position)
                        : _ctx.CurrentTarget.position;

                    moveDest.y = _ctx.transform.position.y;

                    MoveTowards(moveDest);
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

        private float GetDistanceToTargetCached()
        {
            if(_currentTargetCollider != null)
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
                if(_ctx.CurrentTarget.gameObject == null)
                {
                    _ctx.CurrentTarget     = null;
                    _currentTargetCollider = null;
                    RecalculateNextWaypoint();
                    return;
                }

                var   health             = _ctx.CurrentTarget.GetComponentInParent<HealthController>();
                float currentSurfaceDist = GetDistanceToTargetCached();

                if(health == null || health.IsDead || currentSurfaceDist > _ctx.DetectionRadius)
                {
                    _ctx.CurrentTarget     = null;
                    _currentTargetCollider = null;
                    RecalculateNextWaypoint();
                    return;
                }
                return;
            }

            if(!IsScanDue()) return;
            int       hitCount     = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.DetectionRadius, _nearbyTargets, _ctx.TargetLayer, QueryTriggerInteraction.Ignore);
            float     closestDist  = Mathf.Infinity;
            Transform bestTarget   = null;
            Collider  bestCollider = null;
            Team      myTeam       = _ctx.MinionSync.Team;

            for(int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _nearbyTargets[i];
                if(hitCollider.gameObject == _ctx.gameObject || hitCollider.isTrigger) continue;

                ITeamable targetTeamable = hitCollider.GetComponentInParent<ITeamable>();

                if(targetTeamable != null && targetTeamable.Team != Team.Neutral && targetTeamable.Team != myTeam)
                {
                    var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                    if(targetHealth != null && !targetHealth.IsDead)
                    {
                        var targetCore = hitCollider.GetComponentInParent<MinionAICore>();
                        if(targetCore != null && targetCore.IsFlying && _ctx.MinionCombat.AttackType == MinionAttackType.Melee)
                            continue; // Ben yakıncıyım, hedef uçuyor. Vuramam, o yüzden radarımdan çıkar!

                        Vector3 closestSurfacePoint = hitCollider.ClosestPoint(_ctx.transform.position);
                        closestSurfacePoint.y = _ctx.transform.position.y;

                        float distToSurface = Vector3.Distance(_ctx.transform.position, closestSurfacePoint);

                        if(distToSurface < closestDist)
                        {
                            closestDist  = distToSurface;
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

            int count = _ctx.WaypointService.GetWaypointCount(_ctx.MinionSync.CurrentLane);
            if(count == 0) return;

            int step     = _ctx.MinionSync.Team == Team.Red ? -1 : 1;
            int oldIndex = _ctx.CurrentWaypointIndex;

            float minDistance  = float.MaxValue;
            int   closestIndex = oldIndex;

            for(int i = 0; i < count; i++)
            {
                Vector3? wp = _ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, i);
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

            Vector3? closestWp = _ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, closestIndex);
            Vector3? nextWp    = _ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, closestIndex + step);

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

                // Ufak bir düzeltme: Tam üstündeyken geri dönmemesi için >= eklendi
                if(Vector3.Dot(dirToNext, dirToMe) >= 0)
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

                if(NavMesh.SamplePosition(targetPosition, out NavMeshHit hit, 5f, NavMesh.AllAreas))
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
