using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class PlayerHUD : MonoBehaviour
    {
        [SerializeField] private GameObject contentRoot;

        [Header("UI Elements")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private TextMeshProUGUI teamGoldText;

        [Header("Skill UI")]
        [SerializeField] private SkillSlotUI basicAttackSlot;
        [SerializeField] private SkillSlotUI secondarySkillSlot;
        [SerializeField] private SkillSlotUI ultimateSkillSlot;
        [SerializeField] private SkillSlotUI mobilitySkillSlot;

        private CharacterCore  _connectedCore;
        private EconomyManager _economyManager;
        private bool           _isInitialized;

        public void Initialize(CharacterCore characterCore, EconomyManager economyManager)
        {
            if(characterCore == null) return;

            _connectedCore  = characterCore;
            _economyManager = economyManager;

            _connectedCore.HealthController.OnHealthChanged.RemoveListener(UpdateHealthUI);
            _connectedCore.HealthController.OnHealthChanged.AddListener(UpdateHealthUI);
            UpdateHealthUI(_connectedCore.HealthController.CurrentHealth, _connectedCore.HealthController.MaxHealth);

            SubscribeToEconomy();

            InitializeSkills();

            SetVisible(true);
            _isInitialized = true;
            Debug.Log($"<color=green>[PlayerHUD]</color> Bağlandı.");
        }

        private void InitializeSkills()
        {
            basicAttackSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Basic), "LMB");
            secondarySkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Secondary), "RMB");
            ultimateSkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Ultimate), "R");
            if(mobilitySkillSlot != null) mobilitySkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Mobility), "SHIFT");
        }

        private void Update()
        {
            if(!_isInitialized || _connectedCore.CombatSystem == null) return;

            UpdateSkillSlot(basicAttackSlot, SkillType.Basic);
            UpdateSkillSlot(secondarySkillSlot, SkillType.Secondary);
            UpdateSkillSlot(ultimateSkillSlot, SkillType.Ultimate);
            if(mobilitySkillSlot != null)
                UpdateSkillSlot(mobilitySkillSlot, SkillType.Mobility);
        }

        private void SubscribeToEconomy()
        {
            if(_economyManager == null) return;

            _economyManager.OnBlueTeamGoldChanged -= UpdateGoldUI;
            _economyManager.OnRedTeamGoldChanged  -= UpdateGoldUI;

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
            if(teamGoldText != null)
                teamGoldText.text = currentGold.ToString();
        }

        private void UpdateSkillSlot(SkillSlotUI slot, SkillType type)
        {
            if(slot == null) return;

            float remaining = _connectedCore.CombatSystem.GetRemainingCooldown(type);
            float total     = _connectedCore.CombatSystem.GetTotalCooldown(type);

            slot.UpdateCooldown(remaining, total);
        }

        public void SetVisible(bool isVisible)
        {
            if(contentRoot != null) contentRoot.SetActive(isVisible);
        }

        private void OnDisable()
        {
            if(_connectedCore != null)
                _connectedCore.HealthController.OnHealthChanged.RemoveListener(UpdateHealthUI);
        }

        private void UpdateHealthUI(float currentHealth, float maxHealth)
        {
            if(healthFillImage != null)
            {
                float fillAmount = maxHealth > 0 ? Mathf.Clamp01(currentHealth / maxHealth) : 0;
                healthFillImage.fillAmount = fillAmount;
                healthFillImage.color      = Color.Lerp(Color.red, Color.green, fillAmount);
            }

            if(healthText != null)
                healthText.text = $"{Mathf.CeilToInt(currentHealth)} / {maxHealth}";

            Debug.Log($"<color=cyan>[UI UPDATE]</color> Can Değişti! Yeni Değer: {currentHealth}/{maxHealth}");

        }
    }
}
