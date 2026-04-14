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

        [Header("Core Stats")]
        public BaseStats Stats;

        [Header("Audio Feedback")]
        public SoundType HitSound = SoundType.Sfx_HitMarker;
        public SoundType FootstepSound = SoundType.Sfx_Footstep;
    }
}
