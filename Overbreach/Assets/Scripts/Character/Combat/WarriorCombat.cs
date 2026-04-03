using System.Collections.Generic;
using System.Threading;
using Character.Combat.Projectile;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Stats")]
        [SerializeField] private float attackRadius = 2.0f;
        [SerializeField] private float attackRange = 1.5f;

        [Header("Secondary Skill (Slash)")]
        [SerializeField] private GameObject slashProjectilePrefab;
        [SerializeField] private Transform slashFirePoint;

        [Header("Ultimate Skill (Ground Smash)")]
        [SerializeField] private float ultimateConeRadius = 8.0f;
        [SerializeField] private float   ultimateConeAngle    = 60f;
        [SerializeField] private float   ultimateDamageMult   = 2.0f;
        [SerializeField] private float   ultimateRecoveryTime = 0.8f;
        [SerializeField] private VfxType ultimateSpikeVfx     = VfxType.None;

        // Combo
        private int   _comboStep     = 0;
        private float _lastComboTime = 0f;

        private readonly Collider[] _hitBuffer = new Collider[20];

        private CancellationTokenSource _ultCts;

        private readonly static int ComboStep       = Animator.StringToHash("ComboStep");
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int Ultimate        = Animator.StringToHash("Ultimate");

        protected override void OnDisable()
        {
            base.OnDisable();
            _ultCts?.Cancel();
        }

        protected override SkillTargetType GetSkillTargetType(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic     => SkillTargetType.Instant,
                       SkillType.Secondary => SkillTargetType.Directional,
                       SkillType.Ultimate  => SkillTargetType.Directional,
                       SkillType.Mobility  => SkillTargetType.Instant,
                       _                   => SkillTargetType.Instant
                   };
        }

        protected override IndicatorData GetIndicatorData(SkillType type)
        {
            return type switch
                   {
                       SkillType.Secondary => new IndicatorData { Range = 15f, Radius                = 2f }, // Slash genişliği
                       SkillType.Ultimate  => new IndicatorData { Range = ultimateConeRadius, Radius = ultimateConeRadius },
                       _                   => new IndicatorData { Range = 0f, Radius                 = 0f }
                   };
        }

        protected override void StartAttackAnimation()
        {
            if(Time.time - _lastComboTime > 1.5f) _comboStep = 0;

            _comboStep     = (_comboStep % 3) + 1;
            _lastComboTime = Time.time;

            Core.Animator.SetFloat(ComboStep, _comboStep);
            Core.Animator.SetTrigger(Attack);
        }

        protected override void StartSecondaryAnimation()
        {
            Core.Animator.SetTrigger(SecondaryAttack);
        }

        protected override void StartUltimateAnimation()
        {
            _ultCts?.Cancel();
            _ultCts = new CancellationTokenSource();
            LockMovement();
            Core.Animator.SetTrigger(Ultimate);
        }

        protected override void StartMobilityAnimation()
        {
            Core.Animator.SetTrigger("Mobility");
        }

        protected override void SpawnBasicAttack(int side)
        {
            float damage = Core.StatsController.Damage.Value;
            DetectAndDamage(damage, attackRange, attackRadius, 360f);
        }

        protected override void SpawnSecondaryAttack()
        {
            if(slashProjectilePrefab == null || slashFirePoint == null) return;

            float absoluteDamage = Core.StatsController.Damage.Value * 1.5f;

            var ray       = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            var targetPoint  = Physics.Raycast(ray, out var hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);
            var direction    = (targetPoint - slashFirePoint.position).normalized;
            var lookRotation = direction != Vector3.zero ? Quaternion.LookRotation(direction) : transform.rotation;

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = Core.RealtimeView.realtime
                          };

            var newProjectileObj = Realtime.Instantiate("Projectile/" + slashProjectilePrefab.name, slashFirePoint.position, lookRotation, options);
            var projectile       = newProjectileObj.GetComponent<BaseProjectile>();

            projectile?.Initialize(Core.CombatBroadcaster, Core.VfxManager, direction, absoluteDamage);
        }

        protected override void SpawnUltimate()
        {
            HandleUltimateImpactAsync(_ultCts.Token).Forget();
        }

        private async UniTaskVoid HandleUltimateImpactAsync(CancellationToken token)
        {
            try
            {
                if(Core.CharacterController != null && !Core.CharacterController.isGrounded)
                {
                    var currentMove = Core.StateMachine.CurrentMovement;
                    currentMove.y                     = -40f;
                    Core.StateMachine.CurrentMovement = currentMove;
                }

                await UniTask.WaitUntil(() => Core.CharacterController != null && Core.CharacterController.isGrounded, cancellationToken: token);

                float damage = Core.StatsController.Damage.Value * ultimateDamageMult;
                DetectAndDamage(damage, ultimateConeRadius / 2f, ultimateConeRadius, ultimateConeAngle);

                if(ultimateSpikeVfx != VfxType.None && Core.VfxManager != null)
                {
                    Vector3    vfxPosition = transform.position;
                    Quaternion vfxRotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);

                    if(Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 5f, groundLayerMask))
                    {
                        vfxPosition.y = hit.point.y;
                    }

                    Core.VfxManager.BroadcastVfx(ultimateSpikeVfx, vfxPosition, vfxRotation);
                }

                await UniTask.Delay(System.TimeSpan.FromSeconds(ultimateRecoveryTime), cancellationToken: token);

                UnlockMovement();
            }
            catch(System.OperationCanceledException)
            {
            }
        }

        private void DetectAndDamage(float damageAmount, float forwardOffset, float radius, float angle)
        {
            if(Core.CombatBroadcaster == null) return;

            var hitList = new List<CombatHitData>();
            var center  = transform.position + (transform.forward * forwardOffset);

            int hitCount = Physics.OverlapSphereNonAlloc(center, radius, _hitBuffer);

            var myTeam = Core.PlayerTeam;

            for(int i = 0; i < hitCount; i++)
            {
                var hit = _hitBuffer[i];
                if(hit.gameObject == gameObject) continue;

                var dirToTarget = (hit.transform.position - transform.position).normalized;
                dirToTarget.y = 0;

                if(Vector3.Angle(transform.forward, dirToTarget) > angle / 2f) continue;

                var targetHealth = hit.GetComponentInParent<HealthController>();

                if(targetHealth != null && targetHealth.EntityID != 0)
                {
                    var targetTeamable = hit.GetComponentInParent<ITeamable>();
                    var targetTeam     = targetTeamable?.Team ?? Team.Neutral;

                    if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                        continue;

                    hitList.Add(new CombatHitData
                                {
                                    TargetEntityID = targetHealth.EntityID,
                                    Damage         = damageAmount,
                                    DamageType     = DamageType.Default,
                                    IsCritical     = false
                                });
                }
            }

            if(hitList.Count > 0)
                Core.CombatBroadcaster.BroadcastHits(hitList);
        }

        public override void CancelAllActions()
        {
            base.CancelAllActions();
            _ultCts?.Cancel();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + (transform.forward * attackRange), attackRadius);

            if(Core == null) return;

            Gizmos.color = Color.cyan;
            Vector3 center = transform.position;

            Quaternion leftRayRotation  = Quaternion.AngleAxis(-ultimateConeAngle / 2, Vector3.up);
            Quaternion rightRayRotation = Quaternion.AngleAxis(ultimateConeAngle / 2, Vector3.up);

            Vector3 leftRayDirection  = leftRayRotation * transform.forward;
            Vector3 rightRayDirection = rightRayRotation * transform.forward;

            Gizmos.DrawLine(center, center + leftRayDirection * ultimateConeRadius);
            Gizmos.DrawLine(center, center + rightRayDirection * ultimateConeRadius);

            int     segments      = 10;
            Vector3 previousPoint = center + leftRayDirection * ultimateConeRadius;
            for(int i = 1; i <= segments; i++)
            {
                float      ratio     = (float)i / segments;
                float      angle     = Mathf.Lerp(-ultimateConeAngle / 2, ultimateConeAngle / 2, ratio);
                Quaternion rot       = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3    nextPoint = center + (rot * transform.forward) * ultimateConeRadius;

                Gizmos.DrawLine(previousPoint, nextPoint);
                previousPoint = nextPoint;
            }
        }
    }
}
