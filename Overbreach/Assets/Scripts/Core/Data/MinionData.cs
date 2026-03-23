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
        public Sprite Icon;
        public int    Cost;
        [TextArea]
        public string Description;

        [Header("Core Stats")]
        public BaseStats Stats;

        [Header("AI & Targeting")]
        public float AttackRange = 1.5f;
        public float DetectionRadius  = 8f;
        public float MaxChaseDistance = 12f;

        [Header("Flying & Healer Settings")]
        public bool IsFlying = false; // Melee birimler vuramasın diye
        public float HealAmount   = 15f;
        public float HealCooldown = 2f;
    }
}
