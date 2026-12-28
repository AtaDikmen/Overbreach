using UnityEngine;

namespace Character
{
    public sealed class RecallSettings : ScriptableObject
    {
        [Min(0.1f)]     public float         duration                = 4f;
        [Range(0f, 1f)] public float         healthFractionPerSecond = 0.2f;
        public                 AnimationClip animationClip;
        public                 GameObject    effect;
        public                 bool          intensified = true;
    }
}
