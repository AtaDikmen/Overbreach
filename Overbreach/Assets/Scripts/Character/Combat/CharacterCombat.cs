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

        // Ateşleme anında kullanmak üzere kaydedilen son konum
        protected Vector3 LastAimedPosition;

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

        protected virtual void OnEnable()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
            {
                Core.StatsController.AttackSpeed.OnValueChanged += UpdateAttackSpeed;
                UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
            }
        }

        protected virtual void OnDisable()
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

            var ray           = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            var targetType    = GetSkillTargetType(_currentlyAimingSkill);
            var indicatorData = GetIndicatorData(_currentlyAimingSkill);

            // Eğer skill'in bir menzili yoksa varsayılan bir uzaklık (örn: 20f) belirleyelim.
            float   maxRange = indicatorData.Range > 0f ? indicatorData.Range : 20f;
            Vector3 targetPos;

            // 1. Normal Durum: Kamera raycast'i yere çarpıyor mu?
            if(Physics.Raycast(ray, out RaycastHit hitInfo, 100f, groundLayerMask))
            {
                targetPos = hitInfo.point;
            }
            else
            {
                // 2. Fallback Durumu: Havaya veya ufka bakılıyor (Raycast boşa düştü)
                // Kameranın yatay (XZ) bakış yönünü alıp karakterin önünde MaxRange kadar uzağa bir nokta koyuyoruz.
                Vector3 camForwardXZ = new Vector3(Core.MainCameraTransform.forward.x, 0, Core.MainCameraTransform.forward.z).normalized;

                // Eğer oyuncu tam yukarı/aşağı bakıyorsa sıfırlanabilir, bu durumda karakterin kendi yönünü baz al.
                if(camForwardXZ == Vector3.zero)
                    camForwardXZ = transform.forward;

                targetPos = transform.position + camForwardXZ * maxRange;
            }

            // 3. Menzil Kısıtlaması (Clamp)
            // Hedeflenen nokta MaxRange'den uzaksa, onu karakterin etrafındaki çembere (MaxRange) geri çek.
            if(targetType == SkillTargetType.AoE && indicatorData.Range > 0)
            {
                Vector3 playerPosXZ = new Vector3(transform.position.x, 0, transform.position.z);
                Vector3 targetPosXZ = new Vector3(targetPos.x, 0, targetPos.z);

                if(Vector3.Distance(playerPosXZ, targetPosXZ) > maxRange)
                {
                    Vector3 dir = (targetPosXZ - playerPosXZ).normalized;
                    // Yükseklik bilgisini (Y) kaybetmemek için sadece X ve Z'de uzaklaştırma yapıyoruz
                    targetPos = transform.position + dir * maxRange;
                }
            }

            // 4. Zemine Yapıştırma (Terrain Hugging)
            // Bulunan hedefin yüksekliğini arazinin gerçek yüksekliğiyle eşleştir. (Engebeli araziler için şart)
            Vector3 rayStart = new Vector3(targetPos.x, transform.position.y + 15f, targetPos.z);
            if(Physics.Raycast(rayStart, Vector3.down, out RaycastHit groundHit, 30f, groundLayerMask))
            {
                targetPos = groundHit.point;
            }
            else
            {
                // Eğer altında hiçbir zemin bulunamazsa (harita dışı vs.) yüksekliği karakterin ayağıyla eşitle
                targetPos.y = transform.position.y;
            }

            // 5. Yerleştirme ve Z-Fighting Önlemi (Yerden 0.15f yukarı kaldır)
            _activeIndicator.transform.position = targetPos + Vector3.up * 0.15f;
            LastAimedPosition                   = targetPos; // Mage ultisi veya diğer skiller için hedeflenen konumu güncelle

            // 6. Directional (Yönlü) Skiller İçin Karakterden Hedefe Doğru Döndürme İşlemi
            if(targetType == SkillTargetType.Directional)
            {
                Vector3 dir = (targetPos - transform.position).normalized;
                dir.y = 0;
                if(dir != Vector3.zero)
                    _activeIndicator.transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        private void ShowIndicator(SkillTargetType targetType)
        {
            HideIndicator();

            var prefabToUse = targetType == SkillTargetType.AoE ? aoeIndicatorPrefab : directionalIndicatorPrefab;
            if(prefabToUse != null)
            {
                _activeIndicator = Instantiate(prefabToUse);

                var data = GetIndicatorData(_currentlyAimingSkill);

                if(targetType == SkillTargetType.AoE)
                {
                    float diameter = data.Radius * 2f;
                    _activeIndicator.transform.localScale = new Vector3(diameter, 0.01f, diameter);
                }
                else if(targetType == SkillTargetType.Directional)
                {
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
        public virtual void SetMainAttackInput(bool isPressed)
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

            if(Time.time >= LastMobilityTime + _mobilityCooldown)
            {
                LastMobilityTime = Time.time;
                StartMobilityAnimation();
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
                    lastTimeTrack = Time.time;
                    startAnimationFunc?.Invoke();
                    OnSkillUsed?.Invoke(skillType, cooldown);
                }
            }
            else // Release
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

        public virtual void CancelAllActions()
        {
            _isMainAttackPressed = false;
            _isAimingSkill       = false;
            HideIndicator();
        }
    }
}
