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
        // Paladin, Assassin and Dragon Knight reuse the swing animations only.
        internal bool HasBattleRush => GetType() == typeof(WarriorCombat);

        internal override float IncomingDamageMultiplier =>
            HasBattleRush && Core.HealthController.CurrentHealth < Core.HealthController.MaxHealth * 0.4f ? 0.85f : 1f;

        protected override float MobilityCooldown =>
            base.MobilityCooldown - Modified(PerkStat.WarriorRushReduction);

        private readonly HashSet<int> _rushed = new();

        internal void BeginRush() => _rushed.Clear();

        internal void RushStep(Vector3 from, Vector3 to)
        {
            if(!Core.RealtimeView.isOwnedLocallySelf || from == to) return;
            var segment = to - from;
            foreach(var enemy in Core.Nearby((from + to) * 0.5f, 1.6f + segment.magnitude * 0.5f, false))
            {
                float t = Mathf.Clamp01(Vector3.Dot(enemy.transform.position - from, segment) / segment.sqrMagnitude);
                if((enemy.transform.position - (from + segment * t)).sqrMagnitude > 1.6f * 1.6f ||
                   !_rushed.Add(enemy.EntityID)) continue;
                Core.Apply(enemy, DamageType.Default, Core.StatsController.Damage.Value * 0.5f);
            }
        }
        private float SlashPower => Modified(PerkStat.WarriorSlashPower, 1.5f);

        [Header("Warrior Stats")]
        [SerializeField] private float attackRadius = 2.0f;
        private                  float AttackRadius => Modified(PerkStat.WarriorSwingRadius, attackRadius);
        [SerializeField] private float attackRange = 1.5f;
        protected                float BasicReach => attackRange + AttackRadius;
        protected bool InSwingArea(Vector3 position) =>
            (position - transform.position - transform.forward * attackRange).sqrMagnitude <= AttackRadius * AttackRadius;

        [Header("Secondary Skill (Slash)")]
        [SerializeField] private GameObject slashProjectilePrefab;
        [SerializeField] private Transform slashFirePoint;

        [Header("Ultimate Skill (Ground Smash)")]
        [SerializeField] private float ultimateConeRadius = 8.0f;
        private                  float   UltimateConeRadius => Modified(PerkStat.WarriorSlamRadius, ultimateConeRadius);
        [SerializeField] private float   ultimateConeAngle = 60f;
        private                  float   UltimateConeAngle => Modified(PerkStat.WarriorSlamAngle, ultimateConeAngle);
        [SerializeField] private float   ultimateDamageMult   = 2.0f;
        [SerializeField] private float   ultimateRecoveryTime = 0.8f;
        [SerializeField] private VfxType ultimateSpikeVfx     = VfxType.None;

        // Combo
        private int   _comboStep     = 0;
        private float _lastComboTime = 0f;

        private readonly Collider[] _hitBuffer = new Collider[20];

        private CancellationTokenSource _ultCts;
        private Mesh                    _cone;
        private float                   _meshRadius, _meshAngle;

        // Scale the ground footprint relative to the authored cone, preserving spike height.
        private Vector3 SlamScale
        {
            get
            {
                float reach     = UltimateConeRadius / Mathf.Max(0.01f, ultimateConeRadius);
                float baseWidth = Mathf.Sin(ultimateConeAngle * 0.5f * Mathf.Deg2Rad);
                float width     = Mathf.Sin(UltimateConeAngle * 0.5f * Mathf.Deg2Rad);
                return new Vector3(reach * width / Mathf.Max(0.001f, baseWidth), 1f, reach);
            }
        }

        [SerializeField] protected Transform     swordJoint;
        private                    TrailRenderer _trail;
        private                    Material      _trailMaterial;
        private static readonly    int           AttackTree = Animator.StringToHash("Attack Tree");
        private static readonly    int           Slash      = Animator.StringToHash("Secondary Attack");

        protected virtual float BladeLength => HasBattleRush ? 1.61f : 1.12f;

        protected override void Start()
        {
            base.Start();
            if(swordJoint == null) return;
            var tip = new GameObject("Blade tip").transform;
            tip.SetParent(swordJoint, false);
            tip.localPosition = new Vector3(-BladeLength, -0.008f, 0f);
            _trail            = tip.gameObject.AddComponent<TrailRenderer>();
            _trailMaterial    = new Material(Resources.Load<Shader>("CombatFeedback"));
            _trailMaterial.SetFloat("_Shape", 3f);
            _trail.sharedMaterial    = _trailMaterial;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.time              = 0.105f;
            _trail.minVertexDistance = 0.025f;
            _trail.startWidth        = 0.21f;
            _trail.endWidth          = 0f;
            _trail.startColor        = new Color(1f, 0.88f, 0.55f, 0.88f);
            _trail.endColor          = new Color(1f, 0.4f, 0.14f, 0f);
            _trail.emitting          = false;
        }

        protected virtual void LateUpdate()
        {
            if(_trail == null || !Core.IsInitialized) return;
            var  state = Core.Animator.GetCurrentAnimatorStateInfo(1);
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
            float radius  = UltimateConeRadius;
            float degrees = UltimateConeAngle;
            if(_cone == null || radius != _meshRadius || degrees != _meshAngle)
            {
                _meshRadius = radius;
                _meshAngle  = degrees;
                const int segments  = 24;
                var       vertices  = new Vector3[segments + 2];
                var       triangles = new int[segments * 3];
                for(int i = 0; i <= segments; i++)
                {
                    float angle = (i / (float)segments - 0.5f) * degrees;
                    vertices[i + 1] = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                    if(i == segments) break;
                    triangles[i * 3 + 1] = i + 1;
                    triangles[i * 3 + 2] = i + 2;
                }
                if(_cone == null) _cone = new Mesh { name = "Ground Smash" };
                _cone.vertices  = vertices;
                _cone.triangles = triangles;
                _cone.RecalculateNormals();
            }
            filter.sharedMesh = _cone;
            StyleIndicator(indicator, 2, new Color(1f, 0.63f, 0.23f), UltimateConeRadius,
                UltimateConeAngle * 0.5f * Mathf.Deg2Rad);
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
                       SkillType.Ultimate => new IndicatorData { Range = UltimateConeRadius, Radius = UltimateConeRadius },
                       _                  => new IndicatorData { Range = 0f, Radius                 = 0f }
                   };
        }

        protected virtual bool TimedSwing => HasBattleRush;

        protected override void StartAttackAnimation()
        {
            if(Time.time - _lastComboTime > 1.5f) _comboStep = 0;

            _comboStep     = (_comboStep % 3) + 1;
            _lastComboTime = Time.time;

            Core.Animator.SetFloat(ComboStep, _comboStep);
            if(!TimedSwing)
            {
                Core.Animator.SetTrigger(Attack);
                return;
            }

            // Start even when the previous swing is transitioning back to None.
            float speed = Mathf.Max(0.1f, CurrentAttackSpeed);
            Core.Animator.SetFloat(AnimIDAttackSpeedMult, speed);
            Core.Animator.CrossFadeInFixedTime("Combat Layer.Attack Tree", 0.045f, 1, 0f);
            // Greatsword clips have no attack events. Time contact at the forward sweep.
            float clipImpact = HasBattleRush
                ? _comboStep switch { 1 => 0.56f, 2  => 0.72f, _  => 0.32f }
                : _comboStep switch { 1 => 0.430f, 2 => 0.389f, _ => 0.271f };
            ScheduleImpact(clipImpact / (1.5f * speed),
                _comboStep == 3 ? SoundType.Sfx_BladeFinish : SoundType.Sfx_BladeSweep);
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
            float damage = Core.StatsController.Damage.Value * Modified(PerkStat.WarriorBladePower, 1f);
            DetectAndDamage(damage, attackRange, AttackRadius, 360f);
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
                Aim.Queue(slashProjectilePrefab, slashFirePoint, Core.StatsController.Damage.Value * SlashPower);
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
                int   hits   = DetectAndDamage(damage, 0f, UltimateConeRadius, UltimateConeAngle);
                if(HasBattleRush && hits > 0)
                {
                    if(Core.Perks?.Has(PerkStat.WarriorSlamRadius) == true) ResetCooldown(SkillType.Secondary);
                    if(hits >= 2 && Core.Perks?.Has(PerkStat.WarriorSlamAngle) == true)
                        ResetCooldown(SkillType.Mobility);
                }

                if(ultimateSpikeVfx != VfxType.None && Core.VfxManager != null)
                {
                    Vector3    vfxPosition = transform.position;
                    Quaternion vfxRotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);

                    if(Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 5f, groundLayerMask))
                    {
                        vfxPosition.y = hit.point.y;
                    }

                    Core.VfxManager.BroadcastVfx(ultimateSpikeVfx, vfxPosition, vfxRotation, scale: SlamScale);
                }

                await UniTask.Delay(System.TimeSpan.FromSeconds(ultimateRecoveryTime), cancellationToken: token);

                UnlockMovement();
            }
            catch(System.OperationCanceledException) when(token.IsCancellationRequested)
            {
            }
        }

        protected virtual float MeleeDamage(HealthController target, float damage) => damage;

        private int DetectAndDamage(float damageAmount, float forwardOffset, float radius, float angle)
        {
            if(Core.CombatBroadcaster == null) return 0;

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

                    if((HasBattleRush && targetHealth.IsDead) || !_hitEntities.Add(targetHealth.EntityID)) continue;
                    hitList.Add(new CombatHitData
                                {
                                    TargetEntityID = targetHealth.EntityID,
                                    Damage         = MeleeDamage(targetHealth, damageAmount),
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
            return hitList.Count;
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
            Gizmos.DrawWireSphere(transform.position + (transform.forward * attackRange), AttackRadius);

            if(Core == null) return;

            Gizmos.color = Color.cyan;
            Vector3 center = transform.position;

            Quaternion leftRayRotation  = Quaternion.AngleAxis(-UltimateConeAngle / 2, Vector3.up);
            Quaternion rightRayRotation = Quaternion.AngleAxis(UltimateConeAngle / 2, Vector3.up);

            Vector3 leftRayDirection  = leftRayRotation * transform.forward;
            Vector3 rightRayDirection = rightRayRotation * transform.forward;

            Gizmos.DrawLine(center, center + leftRayDirection * UltimateConeRadius);
            Gizmos.DrawLine(center, center + rightRayDirection * UltimateConeRadius);

            int     segments      = 10;
            Vector3 previousPoint = center + leftRayDirection * UltimateConeRadius;
            for(int i = 1; i <= segments; i++)
            {
                float      ratio     = (float)i / segments;
                float      angle     = Mathf.Lerp(-UltimateConeAngle / 2, UltimateConeAngle / 2, ratio);
                Quaternion rot       = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3    nextPoint = center + (rot * transform.forward) * UltimateConeRadius;

                Gizmos.DrawLine(previousPoint, nextPoint);
                previousPoint = nextPoint;
            }
        }
    }
}
