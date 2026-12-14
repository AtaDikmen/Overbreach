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
        [SerializeField] private TowerData[] towers;
        public TowerData[] Towers => towers;

        [Header("Economy Settings")]
        [Min(0), Tooltip("Kuleyi yıkan takıma verilen altın.")]
        public int TowerKillReward = 100;

        private readonly Dictionary<TowerType, TowerData> _byType = new();
        private readonly Dictionary<string, TowerData>    _byId   = new();

        private void OnEnable()   => Rebuild();
        private void OnValidate() => Rebuild();

        private void Rebuild()
        {
            _byType.Clear();
            _byId.Clear();
            if(towers == null) return;
            foreach(var tower in towers)
            {
                if(tower == null || tower.TowerType == TowerType.None || string.IsNullOrWhiteSpace(tower.TowerID) ||
                   _byType.ContainsKey(tower.TowerType) || _byId.ContainsKey(tower.TowerID))
                {
                    Debug.LogError("[TowerDB] Eksik veya tekrarlanan kule tanımı.", this);
                    continue;
                }
                _byType.Add(tower.TowerType, tower);
                _byId.Add(tower.TowerID, tower);
            }
        }

        public TowerData GetTowerData(TowerType type) => _byType.GetValueOrDefault(type);
        public TowerData GetTowerData(string    id)   => id == null ? null : _byId.GetValueOrDefault(id);
    }
}
