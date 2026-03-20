using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "New Nexus Data", menuName = "Overbreach/Nexus Data")]
    public class NexusData : ScriptableObject
    {
        [Header("Identity")]
        public string NexusName = "Main Nexus";
        [TextArea] public string Description = "Takımın kalbi. Yıkılırsa oyun biter.";

        [Header("Combat Visuals")]
        public GameObject ProjectilePrefab;

        [Header("Core Stats")]
        public BaseStats Stats;

        [Header("Combat (Static)")]
        public float AttackRange = 20f;
    }
}
