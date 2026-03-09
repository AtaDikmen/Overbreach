using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class SkillSlotUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Image skillIcon;
        [SerializeField] private Image           cooldownOverlay;
        [SerializeField] private TextMeshProUGUI cooldownText;
        [SerializeField] private TextMeshProUGUI keyBindText;

        public void Initialize(Sprite icon, string keyBind)
        {
            if(skillIcon != null) skillIcon.sprite   = icon;
            if(keyBindText != null) keyBindText.text = keyBind;

            ResetCooldown();
        }

        public void UpdateCooldown(float currentTimer, float totalCooldown)
        {
            if(currentTimer <= 0)
            {
                ResetCooldown();
                return;
            }

            // 1. Overlay'i güncelle (0 = boş, 1 = dolu)
            if(cooldownOverlay != null)
            {
                cooldownOverlay.fillAmount = currentTimer / totalCooldown;
                cooldownOverlay.enabled    = true;
            }

            // 2. Text'i güncelle (0.0 formatında)
            if(cooldownText != null)
            {
                cooldownText.text    = currentTimer.ToString("F1"); // Örn: 3.2
                cooldownText.enabled = true;
            }

            // İkon rengini biraz koyulaştır (isteğe bağlı görsel cila)
            if(skillIcon != null) skillIcon.color = Color.gray;
        }

        private void ResetCooldown()
        {
            if(cooldownOverlay != null)
            {
                cooldownOverlay.fillAmount = 0;
                cooldownOverlay.enabled    = false;
            }

            if(cooldownText != null)
            {
                cooldownText.text    = "";
                cooldownText.enabled = false;
            }

            if(skillIcon != null) skillIcon.color = Color.white;
        }
    }
}
