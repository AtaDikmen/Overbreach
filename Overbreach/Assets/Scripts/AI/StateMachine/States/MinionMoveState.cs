using Character;
using UnityEngine;
using Enums;
using Interfaces;

namespace AI.StateMachine.States
{
    public class MinionMoveState : MinionState
    {
        private readonly Collider[] _nearbyTargets = new Collider[15];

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
            }

            // State'e girdiğinde hedef yoksa, doğrudan ileriye (Yeşil Çizgiye) rotayı ayarla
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
                float distanceToSurface = GetDistanceToTarget(_ctx.transform, _ctx.CurrentTarget);

                if(distanceToSurface <= _ctx.Stats.AttackRange)
                {
                    SwitchState(_factory.Attack());
                    return;
                }

                // TASMA (LEASH) KOPMASI: Minyon koridordan çok fazla uzaklaştıysa
                if(Vector3.Distance(_ctx.transform.position, _ctx.LeashAnchor) > _ctx.Stats.MaxChaseDistance)
                {
                    // Düşmanı bırak ve sadece İLERİ (koridordaki yeni noktana) yürü.
                    // Asla geriye veya LeashAnchor'a yürüme!
                    _ctx.CurrentTarget = null;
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

        private void FindTarget()
        {
            if(_ctx.CurrentTarget != null)
            {
                var health = _ctx.CurrentTarget.GetComponentInParent<HealthController>();
                // Hedef öldü veya menzilden çıktı
                if(health == null || health.IsDead || Vector3.Distance(_ctx.transform.position, _ctx.CurrentTarget.position) > _ctx.Stats.DetectionRadius)
                {
                    // Savaş bitti! Sadece ileri (Yeşil Çizgiye) rotayı hesapla. Başka hiçbir şeye karışma.
                    _ctx.CurrentTarget = null;
                    RecalculateNextWaypoint();
                    return;
                }
                else
                {
                    return; // Hedef hala geçerli
                }
            }

            int       hitCount    = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.Stats.DetectionRadius, _nearbyTargets, _ctx.TargetLayer);
            float     closestDist = Mathf.Infinity;
            Transform bestTarget  = null;
            Team      myTeam      = _ctx.SyncComp.Team;

            for(int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _nearbyTargets[i];
                if(hitCollider.gameObject == _ctx.gameObject) continue;

                ITeamable targetTeamable = hitCollider.GetComponentInParent<ITeamable>();

                if(targetTeamable != null && targetTeamable.Team != Team.Neutral && targetTeamable.Team != myTeam)
                {
                    var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                    if(targetHealth != null && !targetHealth.IsDead)
                    {
                        float dist = Vector3.Distance(_ctx.transform.position, hitCollider.transform.position);
                        if(dist < closestDist)
                        {
                            closestDist = dist;
                            bestTarget  = hitCollider.transform;
                        }
                    }
                }
            }
            _ctx.CurrentTarget = bestTarget;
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

            // En yakın noktayı bul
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

            if(Vector3.SqrMagnitude(_lastDestination - targetPosition) > (_destinationUpdateThreshold * _destinationUpdateThreshold))
            {
                _ctx.Agent.SetDestination(targetPosition);
                _lastDestination = targetPosition;
            }

            _ctx.Agent.speed = _ctx.Stats.MoveSpeed.Value;
        }

        private void MoveAlongWaypoints()
        {
            if(_ctx.WaypointService == null) return;

            // Çapayı peşinden sürüklemeye devam et (Ormana çok saparlarsa tasmanın kopması için lazım)
            _ctx.LeashAnchor = _ctx.transform.position;

            int      step           = _ctx.SyncComp.Team == Team.Red ? -1 : 1;
            Vector3? targetWaypoint = _ctx.WaypointService.GetWaypoint(_ctx.SyncComp.CurrentLane, _ctx.CurrentWaypointIndex);

            if(targetWaypoint.HasValue)
            {
                Vector3 desiredPosition = targetWaypoint.Value;
                desiredPosition.y = _ctx.transform.position.y;

                float distanceToWaypoint = Vector3.Distance(_ctx.transform.position, desiredPosition);

                // 1. KONTROL: Fiziksel olarak yeterince yaklaştı mı? (Threshold)
                bool reachedByDistance = distanceToWaypoint < _ctx.WaypointThreshold;

                // 2. KONTROL : Nokta NavMesh'in dışındaysa ama minyon gidebileceği en uç sınıra kadar dayandıysa kabul et!
                bool reachedByNavMesh = !_ctx.Agent.pathPending &&
                                        _ctx.Agent.hasPath &&
                                        _ctx.Agent.remainingDistance <= _ctx.WaypointThreshold;

                if(reachedByDistance || reachedByNavMesh)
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
