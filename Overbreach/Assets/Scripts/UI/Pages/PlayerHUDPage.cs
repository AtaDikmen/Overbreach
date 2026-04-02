using Character;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using PrimeTween;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Pages
{
    public class PlayerHUDPage : UIPage
    {
        public override UIPageType PageType => UIPageType.PlayerHUD;

        private VisualElement _pageRoot;
        private VisualElement _healthFillBar;
        private Label         _healthText;
        private Label         _teamGoldText;
        private Label         _countdownText;
        private VisualElement _damageOverlay;

        // Skill Slotları
        private SkillSlotUI _basicAttackSlot;
        private SkillSlotUI _secondarySkillSlot;
        private SkillSlotUI _ultimateSkillSlot;
        private SkillSlotUI _mobilitySkillSlot;

        private CharacterCore           _connectedCore;
        private EconomyManager          _economyManager;
        private CancellationTokenSource _countdownCts;

        private Tween _damageTween;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageRoot      = root.Q<VisualElement>("Root");
            _healthFillBar = root.Q<VisualElement>("Img_HealthFill");
            _healthText    = root.Q<Label>("Lbl_Health");
            _teamGoldText  = root.Q<Label>("Lbl_TeamGold");
            _countdownText = root.Q<Label>("Lbl_Countdown");

            _damageOverlay = root.Q<VisualElement>("Img_DamageOverlay");
            if(_damageOverlay != null) _damageOverlay.style.opacity = 0f;

            _basicAttackSlot    = new SkillSlotUI(root, "Slot_BasicAttack");
            _secondarySkillSlot = new SkillSlotUI(root, "Slot_SecondarySkill");
            _ultimateSkillSlot  = new SkillSlotUI(root, "Slot_UltimateSkill");
            _mobilitySkillSlot  = new SkillSlotUI(root, "Slot_MobilitySkill");

            if(_countdownText != null) _countdownText.style.display = DisplayStyle.None;

            Hide();
        }

        public void Initialize(CharacterCore characterCore, EconomyManager economyManager)
        {
            _connectedCore  = characterCore;
            _economyManager = economyManager;

            _connectedCore.HealthController.OnHealthChanged.AddListener(UpdateHealthUI);
            _connectedCore.HealthController.OnDamageTaken.AddListener(PlayDamageOverlay); // YENİ

            UpdateHealthUI(_connectedCore.HealthController.CurrentHealth, _connectedCore.HealthController.MaxHealth);

            _connectedCore.CombatSystem.OnSkillUsed += HandleSkillUsed;

            SubscribeToEconomy();
            InitializeSkills();
        }

        private void InitializeSkills()
        {
            _basicAttackSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Basic), "LMB");
            _secondarySkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Secondary), "RMB");
            _ultimateSkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Ultimate), "R");
            _mobilitySkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Mobility), "SHIFT");
        }

        private void SubscribeToEconomy()
        {
            if(_economyManager == null) return;

            switch(_connectedCore.PlayerTeam)
            {
                case Team.Blue:
                    _economyManager.OnBlueTeamGoldChanged += UpdateGoldUI;
                    break;
                case Team.Red:
                    _economyManager.OnRedTeamGoldChanged += UpdateGoldUI;
                    break;
            }
        }

        private void UpdateGoldUI(int currentGold)
        {
            if(_teamGoldText != null)
                _teamGoldText.text = currentGold.ToString();
        }

        private void HandleSkillUsed(SkillType type, float cooldownAmount)
        {
            switch(type)
            {
                case SkillType.Basic:
                    _basicAttackSlot.StartCooldown(cooldownAmount);
                    break;
                case SkillType.Secondary:
                    _secondarySkillSlot.StartCooldown(cooldownAmount);
                    break;
                case SkillType.Ultimate:
                    _ultimateSkillSlot.StartCooldown(cooldownAmount);
                    break;
                case SkillType.Mobility:
                    _mobilitySkillSlot.StartCooldown(cooldownAmount);
                    break;
            }
        }

        private void UpdateHealthUI(float currentHealth, float maxHealth)
        {
            if(_healthFillBar != null)
            {
                float fillPercentage = maxHealth > 0 ? Mathf.Clamp01(currentHealth / maxHealth) * 100f : 0;
                _healthFillBar.style.width = Length.Percent(fillPercentage);
            }

            if(_healthText != null)
                _healthText.text = $"{Mathf.CeilToInt(currentHealth)} / {maxHealth}";
        }

        private void PlayDamageOverlay()
        {
            if(_damageOverlay == null) return;
            _damageTween.Stop();
            _damageTween = Tween.Custom(startValue: 1f, endValue: 0f, duration: 0.4f,
                onValueChange: val => _damageOverlay.style.opacity = val,
                ease: Ease.OutQuad);
        }

        public void ShowCountdown(int seconds)
        {
            if(_countdownText == null) return;

            _countdownCts?.Cancel();
            _countdownCts = new CancellationTokenSource();

            CountdownRoutineAsync(seconds, _countdownCts.Token).Forget();
        }

        private async UniTaskVoid CountdownRoutineAsync(int seconds, CancellationToken token)
        {
            _countdownText.style.display = DisplayStyle.Flex;

            for(int i = seconds; i > 0; i--)
            {
                _countdownText.text = i.ToString();

                _countdownText.style.scale = new StyleScale(new Scale(new Vector3(1.5f, 1.5f, 1f)));
                Tween.Custom(1.5f, 1f, 0.3f, onValueChange: val =>
                        _countdownText.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))),
                    ease: Ease.OutBack);

                await UniTask.Delay(1000, cancellationToken: token);
            }

            _countdownText.text = "Ready!";

            _countdownText.style.scale = new StyleScale(new Scale(new Vector3(2f, 2f, 1f)));
            Tween.Custom(2f, 1f, 0.5f, onValueChange: val =>
                    _countdownText.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))),
                ease: Ease.OutElastic);

            await UniTask.Delay(1000, cancellationToken: token);
            _countdownText.style.display = DisplayStyle.None;
        }

        public override void Show() => _pageRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageRoot.style.display = DisplayStyle.None;

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _damageTween.Stop();

            if(_connectedCore?.HealthController != null)
            {
                _connectedCore.HealthController.OnHealthChanged.RemoveListener(UpdateHealthUI);
                _connectedCore.HealthController.OnDamageTaken.RemoveListener(PlayDamageOverlay);
            }

            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
        }
    }
}
