using System.Collections.Generic;
using System.Threading;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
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
        private Mesh _cone;
        [SerializeField] private Transform swordJoint;
        private TrailRenderer _trail;
        private Material _trailMaterial;
        private static readonly int AttackTree = Animator.StringToHash("Attack Tree");
        private static readonly int Slash = Animator.StringToHash("Secondary Attack");

        protected override void Start()
        {
            base.Start();
            if(swordJoint == null) return;
            var tip = new GameObject("Blade tip").transform;
            tip.SetParent(swordJoint, false);
            tip.localPosition = new Vector3(-1.12f, -0.008f, 0f);
            _trail = tip.gameObject.AddComponent<TrailRenderer>();
            _trailMaterial = new Material(Resources.Load<Shader>("CombatFeedback"));
            _trailMaterial.SetFloat("_Shape", 3f);
            _trail.sharedMaterial = _trailMaterial;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.time = 0.105f;
            _trail.minVertexDistance = 0.025f;
            _trail.startWidth = 0.21f;
            _trail.endWidth = 0f;
            _trail.startColor = new Color(1f, 0.88f, 0.55f, 0.88f);
            _trail.endColor = new Color(1f, 0.4f, 0.14f, 0f);
            _trail.emitting = false;
        }

        private void LateUpdate()
        {
            if(_trail == null || !Core.IsInitialized) return;
            var state = Core.Animator.GetCurrentAnimatorStateInfo(1);
            bool swing = state.shortNameHash == AttackTree || state.shortNameHash == Slash;
            _trail.emitting = swing && state.normalizedTime > 0.13f && state.normalizedTime < 0.49f &&
                              !Core.HealthController.IsDead && !IsInvulnerable;
        }
        private readonly HashSet<int> _hitEntities = new HashSet<int>();

        protected override void ConfigureDirection(GameObject indicator, SkillType skill)
        {
            if(skill != SkillType.Ultimate) return;
            var filter = indicator.GetComponentInChildren<MeshFilter>();
            if(filter == null) return;
            indicator.transform.localScale = Vector3.one;
            filter.transform.localPosition = Vector3.zero;
            if(_cone == null)
            {
                const int segments = 24;
                var vertices = new Vector3[segments + 2];
                var triangles = new int[segments * 3];
                for(int i = 0; i <= segments; i++)
                {
                    float angle = (i / (float)segments - 0.5f) * ultimateConeAngle;
                    vertices[i + 1] = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * ultimateConeRadius;
                    if(i == segments) break;
                    triangles[i * 3 + 1] = i + 1;
                    triangles[i * 3 + 2] = i + 2;
                }
                _cone = new Mesh { name = "Ground Smash", vertices = vertices, triangles = triangles };
                _cone.RecalculateNormals();
            }
            filter.sharedMesh = _cone;
            StyleIndicator(indicator, 2, new Color(1f, 0.63f, 0.23f), ultimateConeRadius,
                ultimateConeAngle * 0.5f * Mathf.Deg2Rad);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_trailMaterial != null) Destroy(_trailMaterial);
            if(_cone != null) Destroy(_cone);
        }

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

        protected override bool PreviewFlight(SkillType type)
        {
            if(type != SkillType.Secondary || slashProjectilePrefab == null) return false;
            Aim.Preview(slashProjectilePrefab, slashFirePoint);
            return true;
        }

        protected override void SpawnSecondaryAttack()
        {
            if(slashProjectilePrefab != null)
                Aim.Queue(slashProjectilePrefab, slashFirePoint, Core.StatsController.Damage.Value * 1.5f);
        }

        protected override bool UltimateSoundOnImpact => true;

        protected override void SpawnUltimate(SoundType sound)
        {
            HandleUltimateImpactAsync(sound, _ultCts.Token).Forget();
        }

        private async UniTaskVoid HandleUltimateImpactAsync(SoundType sound, CancellationToken token)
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

                Core.NetworkAudio.BroadcastPlaySound(sound, transform.position);
                float damage = Core.StatsController.Damage.Value * ultimateDamageMult;
                DetectAndDamage(damage, 0f, ultimateConeRadius, ultimateConeAngle);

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
            catch(System.OperationCanceledException) when(token.IsCancellationRequested)
            {
            }
        }

        private void DetectAndDamage(float damageAmount, float forwardOffset, float radius, float angle)
        {
            if(Core.CombatBroadcaster == null) return;

            _hitEntities.Clear();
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

                    if(!_hitEntities.Add(targetHealth.EntityID)) continue;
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
            {
                Core.StateMachine.PulseCamera(angle < 360f ? 0.72f : _comboStep == 3 ? 0.42f : 0.18f);
                Core.CombatBroadcaster.BroadcastHits(hitList);
            }
        }

        public override void CancelAllActions()
        {
            base.CancelAllActions();
            Core.Animator.ResetTrigger(Ultimate);
            Core.Animator.Play("FullBody Action Layer.None", 2, 0f);
            _comboStep = 0;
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
