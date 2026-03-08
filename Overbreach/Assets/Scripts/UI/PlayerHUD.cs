using Character;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace UI
{
    public class PlayerHUD : MonoBehaviour
    {
        [Header("Görsel Kısım")]
        [SerializeField] private GameObject contentRoot;

        [Header("UI Elements")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TextMeshProUGUI healthText;

        private HealthController _connectedHealth;

        public void Initialize(HealthController playerHealth)
        {
            if(playerHealth == null) return;

            _connectedHealth = playerHealth;

            _connectedHealth.OnHealthChanged.RemoveListener(UpdateHealthUI);
            _connectedHealth.OnHealthChanged.AddListener(UpdateHealthUI);

            UpdateHealthUI(_connectedHealth.CurrentHealth, _connectedHealth.MaxHealth);

            SetVisible(true);
            Debug.Log($"<color=green>[PlayerHUD]</color> Bağlandı.");
        }

        public void SetVisible(bool isVisible)
        {
            if(contentRoot != null) contentRoot.SetActive(isVisible);
        }

        private void OnDisable()
        {
            if(_connectedHealth != null)
                _connectedHealth.OnHealthChanged.RemoveListener(UpdateHealthUI);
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
