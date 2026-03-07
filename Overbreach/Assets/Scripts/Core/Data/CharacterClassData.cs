using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "NewCharacterClass", menuName = "Overbreach/Character Class Data")]
    public class CharacterClassData : ScriptableObject
    {
        [Header("Identity")]
        public string ClassName;
        public string ClassID;

        [Header("Visuals")]
        public GameObject Prefab;
        public            Sprite ClassIcon;
        [TextArea] public string Description;

        [Header("Base Stats")]
        public float MaxHealth = 100f;
        public float BaseMoveSpeed = 5f;
        public float BaseDamage    = 10f;
        public float BaseAttackSpeed = 1.0f;
        public float BaseArmor     = 0f;
    }
}
