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

        [Header("Core Stats")]
        public BaseStats Stats;
        public float AttackRange = 15f;
    }
}
