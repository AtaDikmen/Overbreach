#if UNITY_EDITOR && SORTIFY
using UnityEditor;
using UnityEngine;

namespace Sortify
{
    [InitializeOnLoad]
    public static class SortifyInitializer
    {
        private static bool _labelDrawn = false;

        static SortifyInitializer()
        {
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI -= OnHierarchyGUI;
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += OnHierarchyGUI;

            EditorApplication.hierarchyChanged += ResetLabelDrawn;
            EditorApplication.update += ResetLabelDrawn;
        }

        public static void Refresh() => EditorApplication.RepaintHierarchyWindow();
        private static void ResetLabelDrawn() => _labelDrawn = false;
        private static void OnHierarchyGUI(EntityId entityId, Rect selectionRect)
        {
            if (EditorApplication.isPlaying)
            {
                if (!_labelDrawn && Event.current.type == EventType.Repaint)
                {
                    float hierarchyWidth = EditorGUIUtility.currentViewWidth;
                    GUIStyle labelStyle = new GUIStyle(EditorStyles.label)
                    {
                        normal = { textColor = Color.white },
                        fontStyle = FontStyle.Normal,
                        alignment = TextAnchor.MiddleCenter
                    };

                    Rect labelRect = new Rect(selectionRect.x, -3, hierarchyWidth, 20);
                    GUI.Label(labelRect, "Play Mode Active - Simplified View", labelStyle);
                    _labelDrawn = true;
                }
            }
            else
            {
                GameObject obj = EditorUtility.EntityIdToObject(entityId) as GameObject;
                if (obj == null)
                    return;

                SortifyDrawer.Draw(selectionRect, obj);
            }
        }
    }
}
#endif
