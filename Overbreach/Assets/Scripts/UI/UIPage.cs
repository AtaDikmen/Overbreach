using Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    public abstract class UIPage : MonoBehaviour
    {
        [SerializeField] protected UIDocument uiDocument;
        
        public abstract UIPageType PageType { get; }

        public virtual void Show()
        {
            if (uiDocument != null && uiDocument.rootVisualElement != null)
                uiDocument.rootVisualElement.style.display = DisplayStyle.Flex;
        }

        public virtual void Hide()
        {
            if (uiDocument != null && uiDocument.rootVisualElement != null)
                uiDocument.rootVisualElement.style.display = DisplayStyle.None;
        }
    }
}
