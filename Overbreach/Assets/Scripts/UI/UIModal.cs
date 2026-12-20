using Audio;
using Cysharp.Threading.Tasks;
using Enums;
using Services.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI
{
    public abstract class UIModal : MonoBehaviour
    {
        [SerializeField] protected UIDocument uiDocument;

        public abstract UIModalType ModalType { get; }

        protected ILocalizationService LocalizationService;
        protected AudioPoolManager     AudioPool;

        private VisualElement _cachedRoot;

        private VisualElement RootContainer
        {
            get
            {
                if(_cachedRoot == null && uiDocument != null && uiDocument.rootVisualElement != null)
                {
                    _cachedRoot = uiDocument.rootVisualElement.Q<VisualElement>("Root");
                }
                return _cachedRoot;
            }
        }

        [Inject]
        public void Construct(ILocalizationService localizationService, AudioPoolManager audioPool)
        {
            LocalizationService = localizationService;
            AudioPool           = audioPool;
        }

        protected virtual void Start()
        {
            if(LocalizationService != null)
            {
                LocalizationService.OnLanguageChanged += HandleLanguageChanged;
                TranslateUIAsync().Forget();
            }

            //Tüm dökümanı dinliyoruz
            if(uiDocument != null && uiDocument.rootVisualElement != null)
            {
                // ClickEvent sayfa içindeki HERHANGİ bir elemana tıklandığında tetiklenir
                uiDocument.rootVisualElement.RegisterCallback<ClickEvent>(OnAnyButtonClicked);
            }
        }

        protected virtual void OnDestroy()
        {
            if(LocalizationService != null)
                LocalizationService.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void OnAnyButtonClicked(ClickEvent evt)
        {
            if(evt.target is Button)
            {
                if(AudioPool != null)
                    AudioPool.PlayLocalSound(SoundType.UI_Click, Vector3.zero);
            }
        }

        public virtual bool TryCancel() => false;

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

        protected virtual async UniTask TranslateUIAsync()
        {
            await UniTask.CompletedTask;
        }
    }
}
