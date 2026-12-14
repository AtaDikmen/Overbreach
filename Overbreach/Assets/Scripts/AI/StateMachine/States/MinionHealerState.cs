using System.Collections.Generic;
using Character;
using Enums;
using Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace AI.StateMachine.States
{
    public class MinionHealerState : MinionState
    {
        private readonly Collider[]   _nearbyTargets = new Collider[64];
        private readonly HashSet<int> _healed        = new();
        private          bool         _wasFollowing;

        private       float _healTimer           = 0f;
        private       float _pathUpdateTimer     = 0f;
        private const float PATH_UPDATE_INTERVAL = 0.25f;

        public MinionHealerState(MinionAICore currentContext, MinionStateFactory stateFactory) : base(currentContext, stateFactory)
        {
        }

        public override void EnterState()
        {
            _ctx.MinionSync.SetState(MinionStateEnum.Walking);
            ScheduleFirstScan();

            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
            {
                _ctx.Agent.isStopped        = false;
                _ctx.Agent.stoppingDistance = 2.5f;
                _ctx.Agent.ResetPath();
            }

            ResetProgress();
            _wasFollowing    = false;
            _pathUpdateTimer = PATH_UPDATE_INTERVAL;
            _healTimer       = _ctx.HealCooldown;
            _ctx.LeashAnchor = _ctx.transform.position; // Doğduğu/Girdiği yeri merkez alır
        }

        public override void UpdateState()
        {
            if(IsScanDue())
            {
                if(_wasFollowing)
                {
                    var lanePoint = RecalculateNextWaypoint();
                    // Escort units along the lane, but never move the leash out into the jungle.
                    if(NavMesh.SamplePosition(lanePoint, out var hit, _ctx.WaypointThreshold, _ctx.Agent.areaMask))
                        _ctx.LeashAnchor = hit.position;
                    if(OutsideLeash) ResumeLane();
                }
                _ctx.Targeting.Scan();
                _wasFollowing = _ctx.CurrentTarget != null;
            }
            HandleMovement();
            HandleAoEHealing();
            HandleSmoothRotation();
        }

        private void Navigate(Vector3 destination)
        {
            if(ResolvePath(ref destination)) _ctx.Agent.SetDestination(destination);
        }

        private void HandleMovement()
        {
            if(!_ctx.Agent.isActiveAndEnabled || !_ctx.Agent.isOnNavMesh) return;

            _pathUpdateTimer += Time.deltaTime;

            if(_pathUpdateTimer >= PATH_UPDATE_INTERVAL)
            {
                _pathUpdateTimer = 0f;

                if(_ctx.CurrentTarget != null)
                {
                    Vector3 destination = _ctx.CurrentTarget.position;

                    // Hold a useful support position instead of backing away to a formation offset.
                    if((_ctx.transform.position - destination).sqrMagnitude <= 16f)
                    {
                        if(_ctx.Agent.hasPath) _ctx.Agent.ResetPath();
                        ResetProgress();
                    }
                    else Navigate(destination);
                }
                else
                {
                    MoveAlongWaypoints();
                }
            }

            if(_ctx.Agent.isStopped && _ctx.CurrentTarget != null)
                _ctx.Agent.isStopped = false;

            _ctx.Agent.speed = _ctx.Stats.MoveSpeed.Value;
        }

        private void MoveAlongWaypoints()
        {
            if(_ctx.WaypointService == null) return;

            // Koridorda yürüdüğü sürece Çapayı (LeashAnchor) güncelleriz.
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
                    var next = _ctx.WaypointService.GetWaypoint(_ctx.MinionSync.CurrentLane, _ctx.CurrentWaypointIndex + step);
                    if(!next.HasValue)
                    {
                        _ctx.Agent.ResetPath();
                        return;
                    }
                    _ctx.CurrentWaypointIndex += step;
                    desiredPosition           =  next.Value;
                }

                Navigate(desiredPosition);
            }
        }

        private void HandleAoEHealing()
        {
            if(!_ctx.RealtimeView.isOwnedLocallySelf) return;

            _healTimer += Time.deltaTime;

            if(_healTimer >= _ctx.HealCooldown)
            {
                _healTimer = 0f;
                ExecuteHealBlast();
            }
        }

        private void ExecuteHealBlast()
        {
            int  hitCount = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.HealRadius, _nearbyTargets, _ctx.TargetLayer, QueryTriggerInteraction.Ignore);
            Team myTeam   = _ctx.MinionSync.Team;

            _healed.Clear();
            HealOnce(_ctx.GetComponent<HealthController>());
            for(int i = 0; i < hitCount; i++)
            {
                var collider = _nearbyTargets[i];
                if(collider.GetComponentInParent<ITeamable>()?.Team == myTeam)
                    HealOnce(collider.GetComponentInParent<HealthController>());
            }
            if(_healed.Count > 0) _ctx.MinionSync.SendHealPulse();
        }

        private void HealOnce(HealthController health)
        {
            if(health == null || health.IsDead || health.CurrentHealth >= health.MaxHealth ||
               health.EntityID == 0 || !_healed.Add(health.EntityID)) return;

            _ctx.MinionCombat.SendHeal(health.EntityID, _ctx.HealAmount);
            _ctx.VfxManager?.BroadcastVfx(VfxType.Status_Healing, health.transform.position, Quaternion.identity, health.EntityID);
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

        public override void ExitState()
        {
            if(_ctx.Agent.isActiveAndEnabled && _ctx.Agent.isOnNavMesh)
            {
                _ctx.Agent.isStopped        = true;
                _ctx.Agent.stoppingDistance = 0f;
            }
        }

        public override void CheckSwitchStates()
        {
        }
    }
}
