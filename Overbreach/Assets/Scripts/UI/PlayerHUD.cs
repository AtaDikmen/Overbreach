using Character;
using Character.Combat;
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
        
        [Header("Skill UI")]
        [SerializeField] private SkillSlotUI basicAttackSlot;
        [SerializeField] private SkillSlotUI secondarySkillSlot;
        [SerializeField] private SkillSlotUI ultimateSkillSlot;
        [SerializeField] private SkillSlotUI mobilitySkillSlot;

        private CharacterCore   _connectedCore;
        private bool            _isInitialized;

        public void Initialize(CharacterCore characterCore)
        {
            if(characterCore == null) return;

            _connectedCore = characterCore;
            _connectedCore.HealthController.OnHealthChanged.RemoveListener(UpdateHealthUI);
            _connectedCore.HealthController.OnHealthChanged.AddListener(UpdateHealthUI);
            UpdateHealthUI(_connectedCore.HealthController.CurrentHealth, _connectedCore.HealthController.MaxHealth);
            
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
            if (!_isInitialized || _connectedCore.CombatSystem == null) return;

            UpdateSkillSlot(basicAttackSlot, SkillType.Basic);
            UpdateSkillSlot(secondarySkillSlot, SkillType.Secondary);
            UpdateSkillSlot(ultimateSkillSlot, SkillType.Ultimate);
            if(mobilitySkillSlot != null)
                UpdateSkillSlot(mobilitySkillSlot, SkillType.Mobility);
        }
        
        private void UpdateSkillSlot(SkillSlotUI slot, SkillType type)
        {
            if (slot == null) return;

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
