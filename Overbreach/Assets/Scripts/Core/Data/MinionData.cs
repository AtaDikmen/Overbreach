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
        public float HealAmount   = 50f;
        public float HealCooldown = 2f;
        public float HealRadius   = 10f;

        [Header("Rewards")]
        [Tooltip("Bu minyon öldüğünde takıma kazandıracağı altın miktarı.")]
        public int RewardGold = 15;
        [Tooltip("Bu minyon öldüğünde oyunculara kazandıracağı XP miktarı.")]
        public int RewardXP = 15;
    }
}
