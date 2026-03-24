using Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    public abstract class UIModal : MonoBehaviour
    {
        [SerializeField] protected UIDocument uiDocument;

        public abstract UIModalType ModalType { get; }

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

        public virtual void Show()
        {
            if(uiDocument == null || uiDocument.rootVisualElement == null)
                return;

            uiDocument.rootVisualElement.style.display = DisplayStyle.Flex;

            if(RootContainer != null)
                RootContainer.style.display = DisplayStyle.Flex;
        }

        public virtual void Hide()
        {
            if(uiDocument == null || uiDocument.rootVisualElement == null)
                return;

            uiDocument.rootVisualElement.style.display = DisplayStyle.None;

            if(RootContainer != null)
                RootContainer.style.display = DisplayStyle.None;
        }
    }
}
