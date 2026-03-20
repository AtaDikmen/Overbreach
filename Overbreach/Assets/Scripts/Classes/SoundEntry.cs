using System;
using Enums;
using Sortify;
using UnityEngine;
using UnityEngine.Audio;

namespace Classes
{
    [Serializable]
    public class SoundEntry
    {
        public SoundType Type;
        public AudioClip[]     Clips;
        public AudioMixerGroup MixerGroup;

        [Header("Playback Settings")]
        public bool IsLoop;
        public bool RandomizePitch;
        [MinMaxSlider(0.1f, 3f)]
        public Vector2 PitchRange = new Vector2(0.9f, 1.1f);

        public bool RandomizeVolume;
        [MinMaxSlider(0.1f, 1f)]
        public Vector2 VolumeRange = new Vector2(0.8f, 1.0f);

        [Header("3D Settings")]
        public bool Is3D = true;
        public float MinDistance = 5f;
        public float MaxDistance = 50f;
    }
}
