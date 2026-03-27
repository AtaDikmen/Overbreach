using System;
using Enums;
using UnityEngine;

namespace Core.Data
{
    [Serializable]
    public class MinionSFXProfile
    {
        [Header("Immediate Sounds")]
        public SoundType SpawnSound;
        public SoundType DeathSound;

        [Header("Idle/Ambience Sounds")]
        public SoundType VoiceAmbience;
        public float MinVoiceInterval = 5f;
        public float MaxVoiceInterval = 12f;

        [Header("Combat Sounds")]
        public SoundType Attack;
        public SoundType Footstep;
    }
}
