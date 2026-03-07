using Character;
using UnityEngine;
using UnityEngine.UI;
using TMPro; // TextMeshPro kullandığını varsayıyorum, yoksa 'Text' kullan.

public class PlayerHUD : MonoBehaviour
{
    // Hızlı erişim için Singleton
    public static PlayerHUD Instance { get; private set; }

    [Header("UI Elements")]
    [SerializeField] private Image _healthFillImage; // "Image Type: Filled" olmalı
    [SerializeField] private TextMeshProUGUI _healthText; // Örn: "100 / 100"

    private void Awake()
    {
        // Singleton Pattern: Sahne değişse de veya yeniden başlasa da tek referans
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // Oyuncu doğduğunda bu fonksiyonu çağırıp kendini UI'a tanıtacak
    public void RegisterPlayer(HealthController playerHealth)
    {
        if (playerHealth == null) return;

        // Eski eventleri temizle (eğer respawn olduysa vs)
        playerHealth.OnHealthChanged.RemoveListener(UpdateHealthUI);
        
        // Yeni evente abone ol
        playerHealth.OnHealthChanged.AddListener(UpdateHealthUI);

        // İlk durumu güncelle
        UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        
        Debug.Log($"<color=green>[UI]</color> Yerel oyuncu UI'a bağlandı. Başlangıç Canı: {playerHealth.CurrentHealth}");
    }

    private void UpdateHealthUI(float currentHealth, float maxHealth)
    {
        // 1. Görsel Güncelleme (Fill Amount 0 ile 1 arasındadır)
        if (_healthFillImage != null)
        {
            float fillAmount = Mathf.Clamp01(currentHealth / maxHealth);
            _healthFillImage.fillAmount = fillAmount;
            
            // Renk değiştirelim (Can azaldıkça kırmızılaşsın)
            _healthFillImage.color = Color.Lerp(Color.red, Color.green, fillAmount);
        }

        // 2. Metin Güncelleme
        if (_healthText != null)
        {
            _healthText.text = $"{Mathf.CeilToInt(currentHealth)} / {maxHealth}";
        }

        // 3. LOGLAMA (Test Amaçlı)
        Debug.Log($"<color=cyan>[UI UPDATE]</color> Can Değişti! Yeni Değer: {currentHealth}/{maxHealth}");
    }
}