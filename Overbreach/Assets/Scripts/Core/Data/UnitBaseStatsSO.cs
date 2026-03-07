using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "NewUnitStats", menuName = "Overbreach/Unit Base Stats")]
    public class UnitBaseStatsSO : ScriptableObject
    {
        [Header("General")]
        public string UnitName;
        
        [Header("Survival")]
        public float MaxHealth = 100f;
        public float Armor = 0f;

        [Header("Combat")]
        public float AttackDamage = 10f;
        public float AttackSpeed = 1.0f;

        [Header("Movement")]
        public float MoveSpeed = 5f;
    }
}
