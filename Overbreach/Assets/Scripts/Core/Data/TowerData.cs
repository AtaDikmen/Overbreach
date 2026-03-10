using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "New Tower Data", menuName = "Overbreach/Tower Data")]
    public class TowerData : ScriptableObject
    {
        [Header("Identity")]
        public string TowerName;
        public GameObject Prefab; // Görsel prefab (eğer dinamik değişecekse)
        public GameObject ProjectilePrefab;

        [Header("Stats")]
        public float MaxHealth = 1000f;
        public float BaseDamage      = 50f;
        public float BaseAttackSpeed = 1.0f;
        public float BaseArmor       = 20f;
        public float AttackRange     = 15f;
    }
}
