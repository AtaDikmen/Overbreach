using System;
using Classes;
using Enums;
using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    public abstract class CharacterCombat : MonoBehaviour
    {
        protected CharacterCore Core;
        protected ProjectileAim Aim { get; private set; }

        protected float CurrentAttackSpeed;

        [Header("Combat Settings")]
        [SerializeField] protected float _secondaryCooldown = 5f;
        [SerializeField] protected float _ultimateCooldown = 60f;
        [SerializeField] protected float _mobilityCooldown = 8f;

        [Header("Targeting & Layers")]
        [SerializeField] protected LayerMask groundLayerMask = ~0;

        [Header("Mobility (Dash) Settings")]
        public float DashDuration = 0.2f;
        public float DashSpeed = 60f;

        [Header("UI & Icons")]
        [SerializeField] protected Sprite basicAttackIcon;
        [SerializeField] protected Sprite secondarySkillIcon;
        [SerializeField] protected Sprite ultimateSkillIcon;
        [SerializeField] protected Sprite mobilitySkillIcon;

        [Header("Indicators (Local Only)")]
        [SerializeField] protected GameObject aoeIndicatorPrefab;
        [SerializeField] protected GameObject directionalIndicatorPrefab;

        public event Action<SkillType, float> OnSkillUsed;

        protected float CalculatedMainCooldown;
        protected float LastMainAttackTime = float.NegativeInfinity;
        protected float LastSecondaryTime  = float.NegativeInfinity;
        protected float LastUltimateTime   = float.NegativeInfinity;
        protected float LastMobilityTime   = float.NegativeInfinity;

        protected         int        AnimIDAttackSpeedMult;
        private           bool       _isMainAttackPressed;
        internal          bool       MainAttackPressed => _isMainAttackPressed;
        private           SkillType? _pending;
        private           SkillType? _buffered;
        private           float      _bufferUntil;
        private           float      _committedAt;
        private           float      _releaseDeadline;
        private           float      _tapUntil = float.NegativeInfinity;
        private           float      _impactAt = float.PositiveInfinity;
        private           SoundType  _impactSound;
        protected virtual bool       BufferBasicTap => false;

        // A scheduled swing owns its impact. Late or blended clip events must not hit twice.
        protected void ScheduleImpact(float delay, SoundType sound)
        {
            _impactAt    = Time.time + delay;
            _impactSound = sound;
        }
        private float _recoverUntil;
        private float _lastFeedback = float.NegativeInfinity;

        protected virtual bool  Channeling               => false;
        protected virtual float SecondaryCooldown        => _secondaryCooldown;
        protected virtual float MobilityCooldown         => _mobilityCooldown;
        internal virtual  float IncomingDamageMultiplier => 1f;
        private           float _lastSecondaryCooldown;

        private bool CanAct => !Channeling && Core.IsInitialized && Core.RealtimeView.isOwnedLocallySelf &&
                               !Core.HealthController.IsDead && !IsCasting && !IsInvulnerable;

        internal bool CanRecall => CanAct && !_isMainAttackPressed && !_isAimingSkill &&
                                   !_pending.HasValue && !_buffered.HasValue &&
                                   Time.time > _tapUntil && Time.time >= _recoverUntil;

        protected bool PreparingUltimate => _pending == SkillType.Ultimate ||
                                            (_isAimingSkill && _currentlyAimingSkill == SkillType.Ultimate);

        // Targeting State
        private bool       _isAimingSkill;
        private SkillType  _currentlyAimingSkill;
        private GameObject _activeIndicator;
        private int        _indicatorPerkCount;
        private Material   _aimMaterial;

        protected virtual void OnDestroy()
        {
            if(_aimMaterial != null) Destroy(_aimMaterial);
        }

        protected void StyleIndicator(GameObject indicator, int shape, Color tint, float radius = 1f, float halfAngle = 0f)
        {
            if(_aimMaterial == null)
                _aimMaterial = new Material(Resources.Load<Shader>("CombatFeedback"));
            _aimMaterial.SetColor("_Tint", tint);
            _aimMaterial.SetFloat("_Shape", shape);
            _aimMaterial.SetFloat("_Radius", radius);
            _aimMaterial.SetFloat("_HalfAngle", halfAngle);
            var surface = indicator.GetComponentInChildren<Renderer>();
            surface.sharedMaterial    = _aimMaterial;
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.receiveShadows    = false;
        }

        // Ateşleme anında kullanmak üzere kaydedilen son konum
        protected Vector3 LastAimedPosition;

        public bool IsInvulnerable { get; private set; }
        public bool IsCasting      { get; protected set; }

        protected virtual void Awake()
        {
            Core                  = GetComponent<CharacterCore>();
            Aim                   = gameObject.AddComponent<ProjectileAim>();
            AnimIDAttackSpeedMult = Animator.StringToHash("AttackSpeedMult");
        }

        protected virtual void Start()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
                InitializeCombatStats();
        }

        protected virtual void OnEnable()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
            {
                Core.StatsController.AttackSpeed.OnValueChanged += UpdateAttackSpeed;
                UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
            }

            GetComponent<CombatBroadcaster>().OnLocalHitCaused += HandleHitFeedback;
        }

        protected virtual void OnDisable()
        {
            _tapUntil      = float.NegativeInfinity;
            _isAimingSkill = false;
            HideIndicator();
            _pending             = _buffered = null;
            _isMainAttackPressed = false;
            UnlockMovement();
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
                Core.StatsController.AttackSpeed.OnValueChanged -= UpdateAttackSpeed;

            GetComponent<CombatBroadcaster>().OnLocalHitCaused -= HandleHitFeedback;
        }

        public void InitializeCombatStats()
        {
            Core.StatsController.AttackSpeed.OnValueChanged -= UpdateAttackSpeed;
            Core.StatsController.AttackSpeed.OnValueChanged += UpdateAttackSpeed;
            UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
        }

        private void UpdateAttackSpeed(float newSpeed)
        {
            CurrentAttackSpeed     = newSpeed;
            CalculatedMainCooldown = (CurrentAttackSpeed > 0) ? (1.0f / CurrentAttackSpeed) * 0.85f : 1.0f;
            Core.Animator.SetFloat(AnimIDAttackSpeedMult, CurrentAttackSpeed);
        }

        private void HandleHitFeedback(CombatHitData hitData)
        {
            if(!Core.IsLocalHuman) return;

            if(Time.time - _lastFeedback < 0.06f) return;
            _lastFeedback = Time.time;
            if(Core.ClassData != null && Core.ClassData.HitSound != SoundType.None)
                Core.AudioPool.PlayLocalSound(Core.ClassData.HitSound, Vector3.zero);
        }

        protected virtual void Update()
        {
            if(!Core.IsInitialized) return;

            if(Core.HealthController != null && Core.HealthController.IsDead) return;

            if(CurrentAttackSpeed <= 0 && Core.StatsController.IsInitialized)
                InitializeCombatStats();

            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            if(_pending.HasValue && Time.time >= _impactAt)
            {
                _impactAt = float.PositiveInfinity;
                Release(_pending.Value, _impactSound);
            }

            // A missing clip event must never leave a movement lock or aim modifier behind.
            if(_pending.HasValue && Time.time >= _releaseDeadline)
            {
                bool held = _isMainAttackPressed;
                CancelAllActions();
                _isMainAttackPressed = held;
            }

            if(_buffered.HasValue)
            {
                if(Time.time > _bufferUntil || !Ready(_buffered.Value)) _buffered = null;
                else if(CanAct && !_pending.HasValue && Time.time >= _recoverUntil)
                {
                    var next = _buffered.Value;
                    _buffered = null;
                    Commit(next);
                }
            }
            HandleMainAttackLogic();
            HandleIndicatorAiming();
        }

    #region Targeting & Indicators
        protected abstract SkillTargetType GetSkillTargetType(SkillType type);

        protected abstract IndicatorData GetIndicatorData(SkillType type);

        // Ordered pairs for levels 2, 3 and 4. Apply to this spawn only.
        protected float Modified(PerkStat stat, float value = 0f) =>
            Core != null && Core.Perks != null ? Core.Perks.Modify(stat, value) : value;

        private void HandleIndicatorAiming()
        {
            if(!_isAimingSkill || _activeIndicator == null || Core.MainCameraTransform == null) return;

            // A level-up can be accepted while a targeting key is held.
            if(Core.Perks != null && _indicatorPerkCount != Core.Perks.SelectedCount)
            {
                ShowIndicator(GetSkillTargetType(_currentlyAimingSkill));
                if(_activeIndicator == null) return;
            }

            var ray           = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            var targetType    = GetSkillTargetType(_currentlyAimingSkill);
            var indicatorData = GetIndicatorData(_currentlyAimingSkill);

            float   maxRange = indicatorData.Range > 0f ? indicatorData.Range : 20f;
            Vector3 targetPos;

            if(targetType == SkillTargetType.Directional)
            {
                // The prefab mesh extends along local +Z from the caster's feet.
                _activeIndicator.transform.SetPositionAndRotation(transform.position + Vector3.up * 0.08f,
                    Quaternion.LookRotation(transform.forward));
                return;
            }

            if(Physics.Raycast(ray, out RaycastHit hitInfo, 100f, groundLayerMask))
            {
                targetPos = hitInfo.point;
            }
            else
            {
                Vector3 camForwardXZ = new Vector3(Core.MainCameraTransform.forward.x, 0, Core.MainCameraTransform.forward.z).normalized;
                if(camForwardXZ == Vector3.zero)
                    camForwardXZ = transform.forward;

                targetPos = transform.position + camForwardXZ * maxRange;
            }

            if(targetType == SkillTargetType.AoE && indicatorData.Range > 0)
            {
                Vector3 playerPosXZ = new Vector3(transform.position.x, 0, transform.position.z);
                Vector3 targetPosXZ = new Vector3(targetPos.x, 0, targetPos.z);

                if(Vector3.Distance(playerPosXZ, targetPosXZ) > maxRange)
                {
                    Vector3 dir = (targetPosXZ - playerPosXZ).normalized;
                    targetPos = transform.position + dir * maxRange;
                }
            }

            Vector3 rayStart = new Vector3(targetPos.x, transform.position.y + 15f, targetPos.z);
            if(Physics.Raycast(rayStart, Vector3.down, out RaycastHit groundHit, 30f, groundLayerMask))
            {
                targetPos = groundHit.point;
            }
            else
            {
                targetPos.y = transform.position.y;
            }

            _activeIndicator.transform.position = targetPos + Vector3.up * 0.15f;
            LastAimedPosition                   = targetPos;


        }

        protected virtual bool PreviewFlight(SkillType type) => false;

        protected virtual Color AreaTint => new Color(0.51f, 0.66f, 1f);

        private void ShowIndicator(SkillTargetType targetType)
        {
            HideIndicator();

            _indicatorPerkCount = Core.Perks?.SelectedCount ?? 0;
            if(PreviewFlight(_currentlyAimingSkill)) return;
            var prefabToUse = targetType == SkillTargetType.AoE ? aoeIndicatorPrefab : directionalIndicatorPrefab;
            if(prefabToUse != null)
            {
                _activeIndicator = Instantiate(prefabToUse);

                foreach(var collider in _activeIndicator.GetComponentsInChildren<Collider>())
                    collider.enabled = false;
                var data = GetIndicatorData(_currentlyAimingSkill);

                if(targetType == SkillTargetType.AoE)
                {
                    ConfigureArea(_activeIndicator, _currentlyAimingSkill);
                    float diameter = data.Radius * 2f;
                    _activeIndicator.transform.localScale = new Vector3(diameter, 0.01f, diameter);
                }
                else if(targetType == SkillTargetType.Directional)
                {
                    StyleIndicator(_activeIndicator, 0, new Color(0.25f, 0.9f, 1f));
                    float width = data.Radius * 2f;
                    _activeIndicator.transform.localScale = new Vector3(width, 0.025f, data.Range);
                    ConfigureDirection(_activeIndicator, _currentlyAimingSkill);
                }
            }
        }

        protected virtual void ConfigureArea(GameObject indicator, SkillType skill) =>
            StyleIndicator(indicator, 1, AreaTint);

        protected virtual void ConfigureDirection(GameObject indicator, SkillType skill)
        {
        }

        private void HideIndicator()
        {
            if(Aim != null) Aim.ClearPreview();
            if(_activeIndicator != null)
            {
                Destroy(_activeIndicator);
                _activeIndicator = null;
            }
        }
    #endregion

    #region Input Handlers
        public virtual void SetMainAttackInput(bool isPressed)
        {
            _isMainAttackPressed = isPressed;
            if(isPressed && BufferBasicTap && CanAct && !_isAimingSkill)
            {
                _tapUntil = Time.time + 0.15f;
                // Consume a ready press now, even if press and release precede the next Update.
                HandleMainAttackLogic();
            }
        }

        private void HandleMainAttackLogic()
        {
            if(!CanAct || _isAimingSkill || _pending.HasValue || _buffered.HasValue || Time.time < _recoverUntil) return;
            if((_isMainAttackPressed || Time.time <= _tapUntil) && CurrentAttackSpeed > 0f && Time.time >= LastMainAttackTime + CalculatedMainCooldown)
                Commit(SkillType.Basic);
        }

        public virtual void OnSecondaryAttackInput(bool pressed) => ProcessSkillInput(SkillType.Secondary, pressed);
        public virtual void OnUltimateInput(bool        pressed) => ProcessSkillInput(SkillType.Ultimate, pressed);

        protected void ResetCooldown(SkillType type)
        {
            if(type == SkillType.Secondary) LastSecondaryTime = float.NegativeInfinity;
            if(type == SkillType.Mobility) LastMobilityTime   = float.NegativeInfinity;
            if(type == SkillType.Ultimate) LastUltimateTime   = float.NegativeInfinity;
            OnSkillUsed?.Invoke(type, 0f);
        }

        public void OnMobilityInput()
        {
            if(!CanAct || Time.time < LastMobilityTime + MobilityCooldown) return;
            // Dash cancels aiming and basic windup, but never spends an unreleased special.
            if(_pending.HasValue && _pending != SkillType.Basic) return;
            bool held = _isMainAttackPressed;
            CancelAllActions();
            _isMainAttackPressed = held;
            LastMobilityTime     = Time.time;
            StartMobilityAnimation();
            PerformMobilityLogic();
            OnSkillUsed?.Invoke(SkillType.Mobility, Mathf.Max(0, LastMobilityTime + MobilityCooldown - Time.time));
        }

        private bool Ready(SkillType type) => type == SkillType.Secondary
            ? Time.time >= LastSecondaryTime + _lastSecondaryCooldown
            : Time.time >= LastUltimateTime + _ultimateCooldown;

        // A bot has already solved its aim. Skip the local player's targeting indicator.
        internal bool TryBotSkill(SkillType type, Vector3? area = null)
        {
            if(!Core.IsBot || !CanAct || _pending.HasValue || _buffered.HasValue ||
               Time.time < _recoverUntil || type is not (SkillType.Secondary or SkillType.Ultimate) ||
               !Ready(type)) return false;
            if(GetSkillTargetType(type) == SkillTargetType.AoE)
            {
                var   aim   = area ?? Core.BotAimPoint;
                float range = GetIndicatorData(type).Range;
                if(Vector3.ProjectOnPlane(aim - transform.position, Vector3.up).sqrMagnitude > range * range ||
                   !Physics.Raycast(aim + Vector3.up * 3f, Vector3.down, out var hit, 12f,
                       groundLayerMask, QueryTriggerInteraction.Ignore)) return false;
                LastAimedPosition = hit.point;
            }
            if(!CanCommit(type)) return false;
            Commit(type);
            return true;
        }

        private void ProcessSkillInput(SkillType type, bool pressed)
        {
            if(!pressed)
            {
                if(!_isAimingSkill || _currentlyAimingSkill != type) return;
                HandleIndicatorAiming();
                _isAimingSkill = false;
                HideIndicator();
            }
            else
            {
                if(!CanAct || !Ready(type) || _isAimingSkill || (_pending.HasValue && _pending != SkillType.Basic)) return;
                if(GetSkillTargetType(type) != SkillTargetType.Instant)
                {
                    _buffered             = null;
                    _isAimingSkill        = true;
                    _currentlyAimingSkill = type;
                    ShowIndicator(GetSkillTargetType(type));
                    HandleIndicatorAiming();
                    return;
                }
            }

            if(!CanAct || !Ready(type)) return;
            if(_pending.HasValue || Time.time < _recoverUntil)
            {
                _buffered    = type;
                _bufferUntil = _pending == SkillType.Basic ? _releaseDeadline : Time.time + 0.1f;
                return;
            }
            Commit(type);
        }

        protected virtual bool CanCommit(SkillType type) => true;

        private void Commit(SkillType type)
        {
            _buffered = null;
            if(!CanCommit(type)) return;
            _pending  = type;
            _tapUntil = float.NegativeInfinity;
            _impactAt = float.PositiveInfinity;
            PreviewFlight(type);
            _committedAt     = Time.time;
            _releaseDeadline = Time.time + (type == SkillType.Basic ? Mathf.Max(2f, CalculatedMainCooldown * 2f) : 4f);
            switch(type)
            {
                case SkillType.Basic:
                    LastMainAttackTime = Time.time;
                    StartAttackAnimation();
                    OnSkillUsed?.Invoke(type, CalculatedMainCooldown);
                    break;
                case SkillType.Secondary:
                    StartSecondaryAnimation();
                    break;
                case SkillType.Ultimate:
                    StartUltimateAnimation();
                    break;
            }
        }
    #endregion

        protected abstract void StartAttackAnimation();
        protected abstract void StartSecondaryAnimation();
        protected abstract void StartUltimateAnimation();
        protected abstract void StartMobilityAnimation();

        public void Release(SkillType type, SoundType sound, int side = 0)
        {
            if(!isActiveAndEnabled || !Core.IsInitialized || Core.HealthController.IsDead) return;
            if(Core.RealtimeView.isOwnedLocallySelf)
            {
                if(_pending != type || !float.IsPositiveInfinity(_impactAt)) return;
                _pending = null;
                if(type != SkillType.Basic) Aim.ClearPreview();
                if(!CanCommit(type)) return;
                if(type == SkillType.Basic)
                    SpawnBasicAttack(side);
                else
                {
                    _recoverUntil = Time.time + 0.16f;
                    if(type == SkillType.Secondary)
                    {
                        LastSecondaryTime      = _committedAt;
                        _lastSecondaryCooldown = SecondaryCooldown;
                        SpawnSecondaryAttack();
                        OnSkillUsed?.Invoke(type, Mathf.Max(0f, LastSecondaryTime + _lastSecondaryCooldown - Time.time));
                    }
                    else
                    {
                        LastUltimateTime = _committedAt;
                        SpawnUltimate(sound);
                        OnSkillUsed?.Invoke(type, Mathf.Max(0f, LastUltimateTime + _ultimateCooldown - Time.time));
                    }
                }
            }

            if(type != SkillType.Ultimate || !UltimateSoundOnImpact)
                Core.AudioPool.PlayLocalSound(sound, transform.position);
        }

        public void PerformMobilityLogic()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            ExecuteMobility();
        }

        protected abstract void SpawnBasicAttack(int side);
        protected abstract void SpawnSecondaryAttack();
        protected virtual  bool UltimateSoundOnImpact => false;
        protected abstract void SpawnUltimate(SoundType sound);

        protected virtual void ExecuteMobility()
        {
            if(Core.StateMachine != null)
                Core.StateMachine.TriggerDash();
        }

        public Sprite GetSkillIcon(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic     => basicAttackIcon,
                       SkillType.Secondary => secondarySkillIcon,
                       SkillType.Ultimate  => ultimateSkillIcon,
                       SkillType.Mobility  => mobilitySkillIcon,
                       _                   => null
                   };
        }

        public void SetInvulnerability(bool state)
        {
            IsInvulnerable = state;
        }

        protected void LockMovement()
        {
            IsCasting = true;
        }

        protected void UnlockMovement()
        {
            IsCasting = false;
        }

        public virtual void CancelAllActions()
        {
            _tapUntil     = float.NegativeInfinity;
            _pending      = null;
            _buffered     = null;
            _recoverUntil = 0f;
            if(Core.Animator != null && Core.Animator.isActiveAndEnabled)
            {
                Core.Animator.ResetTrigger("Attack");
                Core.Animator.ResetTrigger("SecondaryAttack");
                Core.Animator.ResetTrigger("Mobility");
                Core.Animator.Play("Combat Layer.None", 1, 0f);
                Core.Animator.Play("Dash Layer.None", 3, 0f);
            }
            _isMainAttackPressed = false;
            _isAimingSkill       = false;
            HideIndicator();
            UnlockMovement();
        }
    }
}
