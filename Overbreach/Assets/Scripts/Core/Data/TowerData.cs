using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "New Tower Data", menuName = "Overbreach/Tower Data")]
    public class TowerData : ScriptableObject
    {
        [Header("Localization Keys")]
        public string NameKey;
        public string DescriptionKey;

        [Header("Identity")]
        public string TowerID;
        public TowerType TowerType;
        public Sprite    Icon;

        [Header("Progression")]
        public List<TowerLevelData> Levels = new List<TowerLevelData>();

        public TowerLevelData GetLevelData(int level)
        {
            int index = level - 1;

            if(Levels == null || Levels.Count == 0) return null;
            if(index < 0) index             = 0;
            if(index >= Levels.Count) index = Levels.Count - 1;

            return Levels[index];
        }

        public int MaxLevel => Levels?.Count ?? 1;

        public int GetTotalCost(int currentLevel)
        {
            int totalCost = 0;
            for(int i = 0; i < currentLevel; i++)
            {
                if(i < Levels.Count)
                    totalCost += Levels[i].Cost;
            }
            return totalCost;
        }
    }
}
