using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "New Minion Data", menuName = "Overbreach/Minion Data")]
    public class MinionData : ScriptableObject
    {
        [Header("Localization Keys")]
        public string NameKey;
        public string DescriptionKey;

        [Header("Identity")]
        public string MinionID;
        public MinionType Type;
        public MinionCategory   Category;
        public MinionAttackType AttackType;
        
        [Header("SFX Profile")]
        public MinionSFXProfile SFXProfile;

        [Header("UI Information")]
        public Sprite Icon;
        public int Cost;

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

        [Header("Dragon AoE Settings (If AttackType is AoE)")]
        [Tooltip("Ateşin vuracağı alanın açısı (Örn: 45 veya 60 derece)")]
        public float AoeConeAngle = 45f;
        [Tooltip("Hasarın saniyede kaç kere uygulanacağı (Örn: 0.5 = yarım saniyede bir vurur)")]
        public float AoeTickRate = 0.5f;

        [Header("Rewards")]
        [Tooltip("Bu minyon öldüğünde takıma kazandıracağı altın miktarı.")]
        public int RewardGold = 15;
        [Tooltip("Bu minyon öldüğünde oyunculara kazandıracağı XP miktarı.")]
        public int RewardXP = 15;
    }
}
