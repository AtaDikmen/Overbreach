using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "TowerDB", menuName = "Overbreach/Database/Tower DB")]
    public class TowerDB : ScriptableObject
    {
        [Header("Towers")]
        [Tooltip("Inspector'dan kule verilerini buraya sürükleyin. Sıra TowerType enum'u ile eşleşmelidir.")]
        [SerializeField] private List<TowerData> towers;

        [Header("Economy Settings")]
        [Tooltip("Kule yıkım bedeli.")]
        public int DestroyCost = 100; 

        public TowerData GetTowerData(TowerType type)
        {
            int index = (int)type - 1; // Enum genelde 1'den başlar, List 0'dan
            if (index >= 0 && index < towers.Count)
                return towers[index];
            
            Debug.LogError($"[TowerDB] Kule verisi bulunamadı! Type: {type}");
            return null;
        }
    }
}
