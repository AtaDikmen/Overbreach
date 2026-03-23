using Cysharp.Threading.Tasks;
using Enums;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.PopUps
{
    public class NarratorPopUp : UIPopUp
    {
        public override UIPopUpType PopUpType => UIPopUpType.Narrator;

        [Header("Animation Settings")]
        [SerializeField] private float fadeDuration = 0.3f;

        private VisualElement _container;
        private Label         _subtitleLabel;
        
        private Tween _currentTween;

        private void Awake()
        {
            if (uiDocument == null) return;

            var root = uiDocument.rootVisualElement;
            // UI Toolkit tarafındaki elemanlarının isimlerini kendi projenize göre güncelleyebilirsin.
            _container     = root.Q<VisualElement>("Con_Narrator"); 
            _subtitleLabel = root.Q<Label>("Txt_Subtitle");

            // Başlangıçta görünmez ve etkileşimsiz yap
            if (_container != null)
            {
                _container.style.opacity = 0f;
                _container.style.display = DisplayStyle.None;
            }
        }

        /// <summary>
        /// Animasyonu başlatır, belirtilen süre kadar ekranda tutar ve sonra Fade Out yapar.
        /// </summary>
        public async UniTask ShowNarratorAsync(string text, float displayDuration)
        {
            if (_container == null) return;

            _currentTween.Stop(); // Eğer önceki animasyon bitmeden yenisi gelirse durdur

            if (_subtitleLabel != null)
                _subtitleLabel.text = text;

            _container.style.display = DisplayStyle.Flex;

            // Fade In
            _currentTween = Tween.Custom(_container.style.opacity.value, 1f, fadeDuration, onValueChange: val => 
                _container.style.opacity = val, ease: Ease.OutQuad);
            
            await _currentTween.ToYieldInstruction();

            // Sesin uzunluğu kadar ekranda bekle
            await UniTask.WaitForSeconds(displayDuration);

            // Fade Out
            _currentTween = Tween.Custom(_container.style.opacity.value, 0f, fadeDuration, onValueChange: val => 
                _container.style.opacity = val, ease: Ease.InQuad);
            
            await _currentTween.ToYieldInstruction();
            
            _container.style.display = DisplayStyle.None;
        }
        
        /// <summary>
        /// Yüksek öncelikli bir ses geldiğinde veya sistem kapandığında anında gizlemek için.
        /// </summary>
        public void HideImmediately()
        {
            _currentTween.Stop();
            if (_container != null)
            {
                _container.style.opacity = 0f;
                _container.style.display = DisplayStyle.None;
            }
        }
    }
}