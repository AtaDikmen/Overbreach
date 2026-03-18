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

        // Skill Slotları (Aynı kalsın, sadece bu class'ın içinde oluşturulacaklar)
        private SkillSlotUI _basicAttackSlot;
        private SkillSlotUI _secondarySkillSlot;
        private SkillSlotUI _ultimateSkillSlot;
        private SkillSlotUI _mobilitySkillSlot;

        private CharacterCore           _connectedCore;
        private EconomyManager          _economyManager;
        private CancellationTokenSource _countdownCts;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageRoot      = root.Q<VisualElement>("Root");
            _healthFillBar = root.Q<VisualElement>("Img_HealthFill");
            _healthText    = root.Q<Label>("Txt_Health");
            _teamGoldText  = root.Q<Label>("Txt_TeamGold");
            _countdownText = root.Q<Label>("Txt_Countdown");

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

        // Yetenek kullanıldığında PrimeTween animasyonunu başlat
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

                // Can barının genişliğini yüzde olarak ayarla
                _healthFillBar.style.width = Length.Percent(fillPercentage);
            }

            if(_healthText != null)
                _healthText.text = $"{Mathf.CeilToInt(currentHealth)} / {maxHealth}";
        }

        // --- COUNTDOWN MANTIĞI BURAYA GELDİ ---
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

                // EKRAN GÖRÜNTÜSÜNDEKİ HATANIN ÇÖZÜMÜ: Custom Tween ile StyleScale tetiklemek
                _countdownText.style.scale = new StyleScale(new Scale(new Vector3(1.5f, 1.5f, 1f)));
                Tween.Custom(1.5f, 1f, 0.3f, onValueChange: val =>
                        _countdownText.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))),
                    ease: Ease.OutBack);

                await UniTask.Delay(1000, cancellationToken: token);
            }

            _countdownText.text = "GAME HAS STARTED!";

            _countdownText.style.scale = new StyleScale(new Scale(new Vector3(2f, 2f, 1f)));
            Tween.Custom(2f, 1f, 0.5f, onValueChange: val =>
                    _countdownText.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))),
                ease: Ease.OutElastic);

            await UniTask.Delay(1000, cancellationToken: token);
            _countdownText.style.display = DisplayStyle.None;
        }

        public override void Show() => _pageRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageRoot.style.display = DisplayStyle.None;

        private void OnDestroy()
        {
            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
        }
    }
}
