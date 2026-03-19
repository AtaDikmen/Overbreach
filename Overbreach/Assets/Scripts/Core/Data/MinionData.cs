using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "New Minion Data", menuName = "Overbreach/Minion Data")]
    public class MinionData : ScriptableObject
    {
        [Header("Identity")]
        public MinionType Type;
        public MinionCategory   Category;
        public MinionAttackType AttackType;

        [Header("UI Information")]
        public string MinionName;
        [TextArea] public string Description;
        public            Sprite Icon;
        public            int    Cost;

        [Header("Stats")]
        public float MaxHealth = 100f;
        public float BaseDamage      = 10f;
        public float BaseAttackSpeed = 1.0f;
        public float BaseMoveSpeed   = 3.5f;
        public float BaseArmor       = 0f;

        [Header("AI & Targeting")]
        public float AttackRange = 1.5f;
        public float DetectionRadius  = 8f;
        public float MaxChaseDistance = 12f;
    }
}
