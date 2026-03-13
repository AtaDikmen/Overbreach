using Character;
using UnityEngine;
using Enums;
using Interfaces;

namespace AI.StateMachine.States
{
    public class MinionMoveState : MinionState
    {
        private readonly Collider[] _nearbyTargets = new Collider[15];

        public MinionMoveState(MinionAIBrain currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.Velocity = Vector3.zero;
            _ctx.SyncComp.SetState(MinionStateEnum.Walking);
        }

        public override void UpdateState()
        {
            FindTarget();

            if(_ctx.CurrentTarget != null)
            {
                float distanceToSurface = GetDistanceToTarget(_ctx.transform, _ctx.CurrentTarget);

                if(distanceToSurface <= _ctx.AttackRange)
                    SwitchState(_factory.Attack());
                else
                    CalculateAndApplySteering(true);
            }
            else
                CalculateAndApplySteering(false);
        }

        public override void ExitState()
        {
            _ctx.Velocity          = Vector3.zero;
            _ctx.Rb.linearVelocity = Vector3.zero;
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
                closestPoint.y = me.position.y; // Yükseklik farkını yoksay
                return Vector3.Distance(me.position, closestPoint);
            }
            return Vector3.Distance(me.position, target.position);
        }

        private void FindTarget()
        {
            if(_ctx.CurrentTarget != null)
            {
                var health = _ctx.CurrentTarget.GetComponentInParent<HealthController>();
                if(health == null || health.IsDead || Vector3.Distance(_ctx.transform.position, _ctx.CurrentTarget.position) > _ctx.DetectionRadius)
                    _ctx.CurrentTarget = null;
                else
                    return;
            }

            int       hitCount    = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.DetectionRadius, _nearbyTargets, _ctx.TargetLayer);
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

        private void CalculateAndApplySteering(bool isChasingTarget)
        {
            if(_ctx.WaypointService == null) return;
            Vector3 totalSteeringForce = Vector3.zero;

            if(isChasingTarget && _ctx.CurrentTarget != null)
            {
                Vector3 desiredPosition = _ctx.CurrentTarget.position;
                desiredPosition.y = _ctx.transform.position.y;
                Vector3 desiredVelocity = (desiredPosition - _ctx.transform.position).normalized * _ctx.MaxSpeed;
                totalSteeringForce += (desiredVelocity - _ctx.Velocity);
            }
            else
            {
                int      step           = _ctx.SyncComp.Team == Team.Red ? -1 : 1;
                Vector3? targetWaypoint = _ctx.WaypointService.GetWaypoint(_ctx.SyncComp.CurrentLane, _ctx.CurrentWaypointIndex);

                if(targetWaypoint.HasValue)
                {
                    Vector3 desiredPosition = targetWaypoint.Value;
                    desiredPosition.y = _ctx.transform.position.y;

                    if(Vector3.Distance(_ctx.transform.position, desiredPosition) < _ctx.WaypointThreshold)
                    {
                        bool isLastNode = (step == 1 && _ctx.WaypointService.IsLastWaypoint(_ctx.SyncComp.CurrentLane, _ctx.CurrentWaypointIndex)) ||
                                          (step == -1 && _ctx.CurrentWaypointIndex == 0);

                        if(isLastNode)
                        {
                            SwitchState(_factory.Idle());
                            return;
                        }
                        else _ctx.CurrentWaypointIndex += step;
                    }

                    Vector3 desiredVelocity = (desiredPosition - _ctx.transform.position).normalized * _ctx.MaxSpeed;
                    totalSteeringForce += (desiredVelocity - _ctx.Velocity);
                }
            }

            totalSteeringForce += Separate() * _ctx.SeparationWeight;

            totalSteeringForce =  Vector3.ClampMagnitude(totalSteeringForce, _ctx.MaxForce);
            _ctx.Velocity      += totalSteeringForce * Time.deltaTime;
            _ctx.Velocity      =  Vector3.ClampMagnitude(_ctx.Velocity, _ctx.MaxSpeed);

            Vector3 finalVelocity = _ctx.Velocity;
            finalVelocity.y        = _ctx.Rb.linearVelocity.y;
            _ctx.Rb.linearVelocity = finalVelocity;

            // --- YÜZÜNÜ DÖNME MANTIĞI (DÜZELTİLDİ) ---
            Vector3 lookDir = _ctx.Velocity;

            // Eğer kovalıyorsak HIZIMIZA DEĞİL, HEDEFE DOĞRU BAK! (Dönme/Dans etme sorununu çözer)
            if(isChasingTarget && _ctx.CurrentTarget != null)
            {
                lookDir = _ctx.CurrentTarget.position - _ctx.transform.position;
            }

            lookDir.y = 0;
            if(lookDir.sqrMagnitude > 0.01f)
            {
                _ctx.transform.rotation = Quaternion.Slerp(_ctx.transform.rotation, Quaternion.LookRotation(lookDir.normalized), Time.deltaTime * 12f);
            }
        }

        private Vector3 Separate()
        {
            Vector3 steeringForce = Vector3.zero;
            int     count         = 0;

            int hitCount = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.SeparationRadius, _ctx.NearbyMinions, _ctx.MinionLayer);

            for(int i = 0; i < hitCount; i++)
            {
                Collider otherMinion = _ctx.NearbyMinions[i];
                if(otherMinion.transform.root == _ctx.transform.root) continue;

                Vector3 directionAwayFromNeighbor = _ctx.transform.position - otherMinion.transform.position;
                directionAwayFromNeighbor.y = 0;
                float distance = directionAwayFromNeighbor.magnitude;

                if(distance > 0 && distance < _ctx.SeparationRadius)
                {
                    Vector3 awayDir = directionAwayFromNeighbor.normalized;

                    float dotProduct = Vector3.Dot(_ctx.transform.forward, -awayDir);
                    if(dotProduct > 0.5f)
                    {
                        Vector3 rightVector = Vector3.Cross(Vector3.up, -awayDir).normalized;
                        float   side        = (_ctx.gameObject.GetInstanceID() % 2 == 0) ? 1f : -1f;

                        // YANLARA KAYMA KUVVETİ DÜŞÜRÜLDÜ (2.5f -> 1.5f) Geniş çember çizmemeleri için
                        awayDir = (awayDir + rightVector * (side * 1.5f)).normalized;
                    }

                    steeringForce += awayDir / distance;
                    count++;
                }
            }

            if(count > 0)
            {
                steeringForce /= count;
                steeringForce =  steeringForce.normalized * _ctx.MaxSpeed;
                steeringForce -= _ctx.Velocity;
            }

            return steeringForce;
        }
    }
}
