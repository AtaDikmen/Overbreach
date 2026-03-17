using System;
using UnityEngine;

namespace Core.Data
{
    [Serializable]
    public class TowerLevelData
    {
        [Header("Economy")]
        [Tooltip("Eğer kule 1. seviyeyse inşa maliyeti, üst seviyeyse o seviyeye yükseltme maliyetidir.")]
        public int Cost;

        [Header("Visuals")]
        public GameObject Prefab;
        public GameObject ProjectilePrefab;

        [Header("Stats")]
        public float MaxHealth = 1000f;
        public float BaseDamage      = 50f;
        public float BaseAttackSpeed = 1.0f;
        public float BaseArmor       = 5f;
        public float AttackRange     = 15f;
    }
}
