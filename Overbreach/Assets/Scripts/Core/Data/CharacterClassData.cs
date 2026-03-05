using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "NewCharacterClass", menuName = "Overbreach/Character Class Data")]
    public class CharacterClassData : ScriptableObject
    {
        [Header("Identity")]
        public string ClassName; // Örn: "Warrior"
        public string ClassID;   // Örn: "warrior_01" (Unique ID)

        [Header("Normcore Settings")]
        public GameObject Prefab;

        [Header("Stats")]
        public float MaxHealth;
        public float MoveSpeedMultiplier = 1.0f;

        [Header("UI")]
        public Sprite ClassIcon;
        [TextArea] public string Description;
    }
}
