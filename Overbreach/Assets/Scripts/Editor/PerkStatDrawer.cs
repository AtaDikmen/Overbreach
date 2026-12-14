using System;
using System.Linq;
using Character.Combat;
using Core.Data;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(PerkStat))]
public sealed class PerkStatDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var    hero   = property.serializedObject.targetObject as CharacterClassData;
        var    combat = hero && hero.Prefab ? hero.Prefab.GetComponent<CharacterCombat>() : null;
        string prefix = combat ? combat.GetType().Name.Replace("Combat", "") : "";
        var stats = Enum.GetValues(typeof(PerkStat)).Cast<PerkStat>()
                        .Where(stat => stat.ToString().StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        var names   = stats.Select(stat => ObjectNames.NicifyVariableName(stat.ToString())).ToArray();
        int current = Array.IndexOf(stats, (PerkStat)property.intValue);
        EditorGUI.BeginProperty(position, label, property);
        int index                                            = EditorGUI.Popup(position, label.text, current, names);
        if(index >= 0 && index != current) property.intValue = (int)stats[index];
        EditorGUI.EndProperty();
    }
}
