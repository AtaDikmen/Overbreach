using Character;
using Enums;
using Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace AI.StateMachine.States
{
    public class MinionHealerState : MinionState
    {
        private readonly Collider[] _nearbyTargets = new Collider[20];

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

            _healTimer       = _ctx.HealCooldown;
            _ctx.LeashAnchor = _ctx.transform.position; // Doğduğu/Girdiği yeri merkez alır
        }

        public override void UpdateState()
        {
            FindAllyTarget();
            HandleMovement();
            HandleAoEHealing();
            HandleSmoothRotation();
        }

        private void FindAllyTarget()
        {
            int  currentTargetPriority = -1;
            bool isCurrentTargetGolem  = false;

            // 1. MEVCUT HEDEFİN GEÇERLİLİĞİNİ KONTROL ET
            if(_ctx.CurrentTarget != null)
            {
                var health = _ctx.CurrentTarget.GetComponentInParent<HealthController>();
                if(health == null || health.IsDead)
                {
                    _ctx.CurrentTarget = null;
                }
                else
                {
                    var core = _ctx.CurrentTarget.GetComponentInParent<MinionAICore>();
                    if(core != null)
                    {
                        currentTargetPriority = core.MinionCombat.MinionType == MinionType.Golem ? 2 : 1;
                        isCurrentTargetGolem  = currentTargetPriority == 2;

                        // ÖNEMLİ DÜZELTME: Hedef Minyon veya Golem ise koridordan kopma (Leash) yaşanmaz.
                        // Çapayı (LeashAnchor) drone'un güncel pozisyonuna taşıyoruz ki kopma tetiklenmesin.
                        _ctx.LeashAnchor = _ctx.transform.position;
                    }
                    else
                    {
                        currentTargetPriority = 0; // Oyuncu

                        // LEASH SADECE OYUNCU İÇİN GEÇERLİDİR!
                        // Oyuncu, drone'u ormana veya üsse çekmeye çalışırsa ve menzil aşılırsa hedefi bırakır.
                        if(Vector3.Distance(_ctx.transform.position, _ctx.LeashAnchor) > _ctx.MaxChaseDistance)
                        {
                            _ctx.CurrentTarget    = null;
                            currentTargetPriority = -1;
                        }
                    }
                }
            }

            if(isCurrentTargetGolem && _ctx.CurrentTarget != null) return;
            if(!IsScanDue()) return;

            // 2. YENİ HEDEF ARAMA
            int hitCount = Physics.OverlapSphereNonAlloc(_ctx.transform.position, _ctx.DetectionRadius, _nearbyTargets, _ctx.TargetLayer, QueryTriggerInteraction.Ignore);

            Transform bestTarget   = _ctx.CurrentTarget;
            int       bestPriority = currentTargetPriority;
            float     closestDist  = Mathf.Infinity;

            Team myTeam = _ctx.MinionSync.Team;

            for(int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _nearbyTargets[i];
                if(hitCollider.gameObject == _ctx.gameObject || hitCollider.isTrigger) continue;

                ITeamable targetTeamable = hitCollider.GetComponentInParent<ITeamable>();
                if(targetTeamable != null && targetTeamable.Team == myTeam)
                {
                    var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                    if(targetHealth != null && !targetHealth.IsDead)
                    {
                        int priority   = 0;
                        var minionCore = hitCollider.GetComponentInParent<MinionAICore>();

                        if(minionCore != null)
                            priority = minionCore.MinionCombat.MinionType == MinionType.Golem ? 2 : 1;

                        float dist = Vector3.Distance(_ctx.transform.position, hitCollider.transform.position);

                        if(priority > bestPriority)
                        {
                            bestPriority = priority;
                            bestTarget   = hitCollider.transform;
                            closestDist  = dist;
                        }
                        else if(priority == bestPriority && priority > currentTargetPriority)
                        {
                            if(dist < closestDist)
                            {
                                bestTarget  = hitCollider.transform;
                                closestDist = dist;
                            }
                        }
                    }
                }
            }

            _ctx.CurrentTarget = bestTarget;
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

                    // GOLEM FORMASYONU: EĞER HEDEF GOLEM İSE ARKASINA GEÇ!
                    var core = _ctx.CurrentTarget.GetComponentInParent<MinionAICore>();
                    if(core != null && core.MinionCombat.MinionType == MinionType.Golem)
                    {
                        // Golem'in baktığı yönün tersine (arkasına) 3 birimlik bir nokta belirle
                        Vector3 behindPos = _ctx.CurrentTarget.position - (_ctx.CurrentTarget.forward * 3.0f);

                        // Bu "arka nokta" NavMesh'in dışında bir duvarın içine falan denk gelmesin diye güvenlik kontrolü yap
                        if(NavMesh.SamplePosition(behindPos, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                        {
                            destination = hit.position;
                        }
                    }

                    _ctx.Agent.SetDestination(destination);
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
                    _ctx.CurrentWaypointIndex += step;
                }

                _ctx.Agent.SetDestination(desiredPosition);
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

            // KENDİSİNİ İYİLEŞTİR
            var myHealth = _ctx.GetComponent<HealthController>();
            if(myHealth != null && !myHealth.IsDead && myHealth.CurrentHealth < myHealth.MaxHealth)
            {
                myHealth.Heal(_ctx.HealAmount);
                if(_ctx.VfxManager != null)
                    _ctx.VfxManager.BroadcastVfx(VfxType.Status_Healing, myHealth.transform.position, Quaternion.identity, myHealth.EntityID);
            }

            // ETRAFI İYİLEŞTİR
            for(int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _nearbyTargets[i];
                if(hitCollider.gameObject == _ctx.gameObject || hitCollider.isTrigger) continue;

                ITeamable targetTeamable = hitCollider.GetComponentInParent<ITeamable>();
                if(targetTeamable != null && targetTeamable.Team == myTeam)
                {
                    var targetHealth = hitCollider.GetComponentInParent<HealthController>();

                    if(targetHealth != null && !targetHealth.IsDead && targetHealth.CurrentHealth < targetHealth.MaxHealth)
                    {
                        targetHealth.Heal(_ctx.HealAmount);

                        if(_ctx.VfxManager != null)
                            _ctx.VfxManager.BroadcastVfx(VfxType.Status_Healing, targetHealth.transform.position, Quaternion.identity, targetHealth.EntityID);
                    }
                }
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
