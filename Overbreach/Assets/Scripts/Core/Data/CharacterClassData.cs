using Character.Combat;
using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "NewCharacterClass", menuName = "Overbreach/Character Class Data")]
    public class CharacterClassData : ScriptableObject
    {
        [Header("Identity")]
        public string NameKey;
        public string ClassID;

        [Header("Visuals")]
        public GameObject Prefab;
        public Sprite Icon;
        [TextArea]
        public string Description;
        [TextArea]
        public string EnglishDescription;
        public string Passive;
        public string EnglishPassive;

        [Header("Core Stats")]
        public BaseStats Stats;

        [Header("Match Perks")]
        [Tooltip("One pair per level, starting at level 2. XP cost is relative to the previous level.")]
        public PerkTier[] PerkTiers;

        public int MaxMatchXp
        {
            get
            {
                int total                            = 0;
                foreach(var tier in PerkTiers) total += tier.XpCost;
                return total;
            }
        }

        [Header("Audio Feedback")]
        public SoundType HitSound = SoundType.Sfx_HitMarker;
        public SoundType FootstepSound = SoundType.Sfx_Footstep;
    }
}
