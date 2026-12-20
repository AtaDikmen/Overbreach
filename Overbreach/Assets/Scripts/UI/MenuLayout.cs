using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    internal static class MenuLayout
    {
        public static void Fit(VisualElement document, string panelName, float width, float height)
        {
            var panel = document.Q(panelName);
            document.Q("Root").RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if (size.x <= 0 || size.y <= 0) return;
                float scale = Mathf.Min(size.x / width, size.y / height);
                panel.style.scale = new Scale(new Vector3(scale, scale, 1));
            });
        }
    }
}
