using UnityEngine;
using UnityEngine.Localization.Settings;

namespace Character.Combat
{
    internal static class SkillReadout
    {
        private static  GUIStyle _label;
        internal static bool     Turkish => LocalizationSettings.SelectedLocale?.Identifier.Code.StartsWith("tr") == true;

        internal static void Draw(string title, string detail, Color tint, float remaining)
        {
            float w        = Mathf.Min(370, Screen.width - 20);
            var   area     = new Rect((Screen.width - w) / 2, Screen.height * 0.69f, w, 58);
            var   original = GUI.color;
            GUI.color = new Color(0.025f, 0.04f, 0.085f, 0.9f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            var text = _label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            text.fontSize  = 15;
            text.fontStyle = FontStyle.Bold;
            GUI.color      = tint;
            GUI.DrawTexture(new Rect(area.x, area.yMax - 3, w * Mathf.Clamp01(remaining), 3), Texture2D.whiteTexture);
            GUI.Label(new Rect(area.x, area.y + 3, w, 27), title, text);
            GUI.color      = Color.white;
            text.fontStyle = FontStyle.Normal;
            text.fontSize  = 13;
            GUI.Label(new Rect(area.x, area.y + 26, w, 24), detail, text);
            GUI.color = original;
        }
    }
}
