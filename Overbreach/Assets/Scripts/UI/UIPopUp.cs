using Enums;
using Services.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cysharp.Threading.Tasks;

namespace UI
{
    public abstract class UIPopUp : MonoBehaviour
    {
        [SerializeField] protected UIDocument uiDocument;

        public abstract UIPopUpType PopUpType { get; }

        protected ILocalizationService LocalizationService;
        private   VisualElement        _cachedRoot;

        private VisualElement RootContainer
        {
            get
            {
                if(_cachedRoot == null && uiDocument != null && uiDocument.rootVisualElement != null)
                    _cachedRoot = uiDocument.rootVisualElement.Q<VisualElement>("Root");

                return _cachedRoot;
            }
        }

        [Inject]
        public void Construct(ILocalizationService localizationService)
        {
            LocalizationService = localizationService;
        }

        protected virtual void Start()
        {
            if(LocalizationService != null)
            {
                LocalizationService.OnLanguageChanged += HandleLanguageChanged;
                TranslateUIAsync().Forget();
            }
        }

        protected virtual void OnDestroy()
        {
            if(LocalizationService != null)
                LocalizationService.OnLanguageChanged -= HandleLanguageChanged;
        }

        public virtual void Show()
        {
            if(uiDocument == null || uiDocument.rootVisualElement == null) return;

            uiDocument.rootVisualElement.style.display = DisplayStyle.Flex;
            if(RootContainer != null) RootContainer.style.display = DisplayStyle.Flex;
        }

        public virtual void Hide()
        {
            if(uiDocument == null || uiDocument.rootVisualElement == null) return;

            uiDocument.rootVisualElement.style.display = DisplayStyle.None;
            if(RootContainer != null) RootContainer.style.display = DisplayStyle.None;
        }

        private void HandleLanguageChanged() => TranslateUIAsync().Forget();

        protected virtual async UniTaskVoid TranslateUIAsync()
        {
            await UniTask.CompletedTask;
        }
    }
}
