using Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    public abstract class UIPopUp : MonoBehaviour
    {
        [SerializeField] protected UIDocument uiDocument;

        public abstract UIPopUpType PopUpType { get; }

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
