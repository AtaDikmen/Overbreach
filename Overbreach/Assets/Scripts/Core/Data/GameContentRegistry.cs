using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "GameContentRegistry", menuName = "Overbreach/Game Content Registry")]
    public class GameContentRegistry : ScriptableObject
    {
        public                   CharacterClassData[] AllClasses;
        [SerializeField] private TowerDB              towerDB;
        public                   TowerData[]          AllTowers => towerDB.Towers;
        public                   MinionData[]         AllUnits;
    }
}
