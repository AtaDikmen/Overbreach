using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    public class SkillSlotUI
    {
        private VisualElement _skillIcon;
        private VisualElement _cooldownOverlay; // Karanlık maske (Yüksekliği %100'den %0'a düşecek)
        private Label         _cooldownText;
        private Label         _keyBindText;

        private Tween _cooldownTween;

        public SkillSlotUI(VisualElement root, string slotName)
        {
            // UI Builder'daki spesifik slotu (Örn: "Slot_BasicAttack") bul ve içindekileri çek
            VisualElement slotRoot = root.Q<VisualElement>(slotName);

            _skillIcon       = slotRoot.Q<VisualElement>("Img_SkillIcon");
            _cooldownOverlay = slotRoot.Q<VisualElement>("Img_CooldownOverlay");
            _cooldownText    = slotRoot.Q<Label>("Txt_Cooldown");
            _keyBindText     = slotRoot.Q<Label>("Txt_KeyBind");

            ResetCooldown();
        }

        public void Initialize(Sprite icon, string keyBind)
        {
            if(_skillIcon != null)
            {
                // UI Toolkit'te arka plan resmi atama
                _skillIcon.style.backgroundImage = new StyleBackground(icon);
            }

            if(_keyBindText != null)
                _keyBindText.text = keyBind;

            ResetCooldown();
        }

        // BU METOT ARTIK UPDATE İÇİNDE ÇAĞRILMAYACAK! Sadece yetenek KULLANILDIĞINDA 1 kez çağrılacak.
        public void StartCooldown(float totalCooldown)
        {
            if(totalCooldown <= 0)
            {
                ResetCooldown();
                return;
            }

            // Varsa eski animasyonu durdur
            _cooldownTween.Stop();

            _cooldownOverlay.style.display = DisplayStyle.Flex;
            _cooldownText.style.display    = DisplayStyle.Flex;

            // Görsel maske animasyonu (%100'den %0'a inerek aydınlanacak)
            // Not: UI Builder'da Overlay'in transform origin'ini (Pivot) "Bottom" (Alt) yaparsan aşağı doğru boşalır.
            int lastSecond = -1;
            _cooldownTween = Tween.Custom(totalCooldown, 0f, totalCooldown,
                                      onValueChange: remaining =>
                                      {
                                          _cooldownOverlay.style.height = Length.Percent(100f * remaining / totalCooldown);
                                          int seconds = Mathf.CeilToInt(remaining);
                                          if(seconds == lastSecond) return;
                                          lastSecond         = seconds;
                                          _cooldownText.text = seconds > 0 ? seconds.ToString() : "";
                                      },
                                      ease: Ease.Linear)
                                  .OnComplete(ResetCooldown); // Bitince her şeyi sıfırla
        }

        public void ResetCooldown()
        {
            _cooldownTween.Stop();

            if(_cooldownOverlay != null)
            {
                _cooldownOverlay.style.height  = Length.Percent(0);
                _cooldownOverlay.style.display = DisplayStyle.None;
            }

            if(_cooldownText != null)
            {
                _cooldownText.text          = "";
                _cooldownText.style.display = DisplayStyle.None;
            }
        }
    }
}
