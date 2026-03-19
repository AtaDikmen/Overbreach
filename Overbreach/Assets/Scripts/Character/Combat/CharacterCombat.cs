using System;
using Enums;
using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    public abstract class CharacterCombat : MonoBehaviour
    {
        protected CharacterCore Core;

        protected float CurrentAttackSpeed;

        [Header("Combat Settings")]
        [SerializeField] protected float _secondaryCooldown = 5f;
        [SerializeField] protected float _ultimateCooldown = 60f;
        [SerializeField] protected float _mobilityCooldown = 8f;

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
        protected float LastMainAttackTime;
        protected float LastSecondaryTime;
        protected float LastUltimateTime;
        protected float LastMobilityTime;

        protected int  AnimIDAttackSpeedMult;
        private   bool _isMainAttackPressed;

        // Targeting State
        private bool       _isAimingSkill;
        private SkillType  _currentlyAimingSkill;
        private GameObject _activeIndicator;

        public bool IsInvulnerable { get; private set; }

        protected virtual void Awake()
        {
            Core                  = GetComponent<CharacterCore>();
            AnimIDAttackSpeedMult = Animator.StringToHash("AttackSpeedMult");
        }

        protected virtual void Start()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
                InitializeCombatStats();
        }

        private void OnEnable()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
            {
                Core.StatsController.AttackSpeed.OnValueChanged += UpdateAttackSpeed;
                UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
            }
        }

        private void OnDisable()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
                Core.StatsController.AttackSpeed.OnValueChanged -= UpdateAttackSpeed;
        }

        public void InitializeCombatStats()
        {
            UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
        }

        private void UpdateAttackSpeed(float newSpeed)
        {
            CurrentAttackSpeed     = newSpeed;
            CalculatedMainCooldown = (CurrentAttackSpeed > 0) ? (1.0f / CurrentAttackSpeed) * 0.85f : 1.0f;
            Core.Animator.SetFloat(AnimIDAttackSpeedMult, CurrentAttackSpeed);
        }

        protected virtual void Update()
        {
            if(!Core.IsInitialized) return;

            if(Core.HealthController != null && Core.HealthController.IsDead) return;

            if(CurrentAttackSpeed <= 0 && Core.StatsController.IsInitialized)
                InitializeCombatStats();

            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            HandleMainAttackLogic();
            HandleIndicatorAiming();
        }

    #region Targeting & Indicators
        protected abstract SkillTargetType GetSkillTargetType(SkillType type);

        protected abstract IndicatorData GetIndicatorData(SkillType type);

        private void HandleIndicatorAiming()
        {
            if(!_isAimingSkill || _activeIndicator == null || Core.MainCameraTransform == null) return;

            var ray       = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            if(Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask))
            {
                // Yere biraz mesafe bırakıyoruz ki z-fighting (titreme) olmasın
                _activeIndicator.transform.position = hitInfo.point + Vector3.up * 0.1f;

                // Directional ise rotasyonunu karakterden hedefe doğru çevir
                if(GetSkillTargetType(_currentlyAimingSkill) == SkillTargetType.Directional)
                {
                    Vector3 dir = (hitInfo.point - transform.position).normalized;
                    dir.y = 0; // Sadece XZ ekseninde dönsün
                    if(dir != Vector3.zero)
                        _activeIndicator.transform.rotation = Quaternion.LookRotation(dir);
                }
            }
        }

        private void ShowIndicator(SkillTargetType targetType)
        {
            HideIndicator(); // Önceden açık varsa kapat

            var prefabToUse = targetType == SkillTargetType.AoE ? aoeIndicatorPrefab : directionalIndicatorPrefab;
            if(prefabToUse != null)
            {
                _activeIndicator = Instantiate(prefabToUse);

                var data = GetIndicatorData(_currentlyAimingSkill);

                if(targetType == SkillTargetType.AoE)
                {
                    // Çap = Yarıçap * 2 (Unity objeleri çap bazlı scale olur)
                    float diameter = data.Radius * 2f;
                    _activeIndicator.transform.localScale = new Vector3(diameter, 0.01f, diameter);
                }
                else if(targetType == SkillTargetType.Directional)
                {
                    // Z ekseni Uzunluk (Range), X ekseni Genişlik (Çap)
                    float width = data.Radius * 2f;
                    _activeIndicator.transform.localScale = new Vector3(width, 1f, data.Range);
                }
            }
        }

        private void HideIndicator()
        {
            if(_activeIndicator != null)
            {
                Destroy(_activeIndicator);
                _activeIndicator = null;
            }
        }
    #endregion

    #region Input Handlers
        public void SetMainAttackInput(bool isPressed)
        {
            _isMainAttackPressed = isPressed;
        }

        private void HandleMainAttackLogic()
        {
            if(_isMainAttackPressed && Time.time >= LastMainAttackTime + CalculatedMainCooldown)
            {
                LastMainAttackTime = Time.time;
                StartAttackAnimation();
                OnSkillUsed?.Invoke(SkillType.Basic, CalculatedMainCooldown);
            }
        }

        public void OnSecondaryAttackInput(bool isPressed)
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            ProcessSkillInput(SkillType.Secondary, isPressed, ref LastSecondaryTime, _secondaryCooldown, StartSecondaryAnimation);
        }

        public void OnUltimateInput(bool isPressed)
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            ProcessSkillInput(SkillType.Ultimate, isPressed, ref LastUltimateTime, _ultimateCooldown, StartUltimateAnimation);
        }

        public void OnMobilityInput()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            // Mobility genelde Instant olur (Dash/Roll). Göstergeye gerek yok.
            if(Time.time >= LastMobilityTime + _mobilityCooldown)
            {
                LastMobilityTime = Time.time;

                // Animasyon varsa oynat (Alt sınıflar içini şimdilik boş bırakabilir)
                StartMobilityAnimation();

                // Animasyondan bağımsız olarak dash'i anında tetikle
                PerformMobilityLogic();

                OnSkillUsed?.Invoke(SkillType.Mobility, _mobilityCooldown);
            }
        }

        private void ProcessSkillInput(SkillType skillType, bool isPressed, ref float lastTimeTrack, float cooldown, Action startAnimationFunc)
        {
            if(Time.time < lastTimeTrack + cooldown) return;

            var targetType = GetSkillTargetType(skillType);

            if(isPressed)
            {
                if(targetType != SkillTargetType.Instant)
                {
                    _isAimingSkill        = true;
                    _currentlyAimingSkill = skillType;
                    ShowIndicator(targetType);
                }
                else
                {
                    // Instant yetenek, direkt ateşle
                    lastTimeTrack = Time.time;
                    startAnimationFunc?.Invoke();
                    OnSkillUsed?.Invoke(skillType, cooldown);
                }
            }
            else // Tuş bırakıldı (Quick Cast on Release)
            {
                if(_isAimingSkill && _currentlyAimingSkill == skillType)
                {
                    _isAimingSkill = false;
                    HideIndicator();

                    lastTimeTrack = Time.time;
                    startAnimationFunc?.Invoke();
                    OnSkillUsed?.Invoke(skillType, cooldown);
                }
            }
        }
    #endregion

        protected abstract void StartAttackAnimation();
        protected abstract void StartSecondaryAnimation();
        protected abstract void StartUltimateAnimation();
        protected abstract void StartMobilityAnimation();

        public void PerformAttackLogic(int side = 0)
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            SpawnBasicAttack(side);
        }

        public void PerformSecondaryLogic()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            SpawnSecondaryAttack();
        }

        public void PerformUltimateLogic()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            SpawnUltimate();
        }

        // Mobility skill tuşuna basıldığında çağrılır (şu an animasyonsuz olduğu için direkt çalışır)
        public void PerformMobilityLogic()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            ExecuteMobility();
        }

        protected abstract void SpawnBasicAttack(int side);
        protected abstract void SpawnSecondaryAttack();
        protected abstract void SpawnUltimate();

        protected virtual void ExecuteMobility()
        {
            if(Core.StateMachine != null)
            {
                Core.StateMachine.TriggerDash();
                Debug.Log("DASH!");
            }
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
        
        public void CancelAllActions()
        {
            _isMainAttackPressed = false;
            _isAimingSkill       = false;
            HideIndicator();
        }
    }
}
