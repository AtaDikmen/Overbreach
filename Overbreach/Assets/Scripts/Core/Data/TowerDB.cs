using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "TowerDB", menuName = "Overbreach/Database/Tower DB")]
    public class TowerDB : ScriptableObject
    {
        [Header("Towers")]
        [Tooltip("Inspector'dan kule verilerini buraya sürükleyin.")]
        [SerializeField] private List<TowerData> towers;

        [Header("Economy Settings")]
        [Tooltip("Kule yıkım bedeli.")]
        public int DestroyCost = 100;

        private Dictionary<TowerType, TowerData> _towerCache;

        private void OnEnable()
        {
            InitializeCache();
        }

        private void InitializeCache()
        {
            _towerCache = new Dictionary<TowerType, TowerData>();
            if(towers == null) return;

            foreach(var tower in towers)
            {
                if(tower != null && tower.TowerType != TowerType.None)
                {
                    if(!_towerCache.TryAdd(tower.TowerType, tower))
                        Debug.LogWarning($"[TowerDB] {tower.TowerType} türünde birden fazla kule verisi tanımlanmış!");
                }
            }
        }

        public TowerData GetTowerData(TowerType type)
        {
            if(type == TowerType.None) return null;

            if(_towerCache == null || _towerCache.Count == 0)
                InitializeCache();

            if(_towerCache != null && _towerCache.TryGetValue(type, out var data))
                return data;

            Debug.LogError($"[TowerDB] Kule verisi bulunamadı! Type: {type}");
            return null;
        }
    }
}
