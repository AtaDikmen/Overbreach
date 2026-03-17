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
        public float MaxHealth = 5000f;
        public float BaseDamage      = 150f;
        public float BaseAttackSpeed = 1.0f;
        public float BaseArmor       = 50f;
        public float AttackRange     = 20f;
    }
}
