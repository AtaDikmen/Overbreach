using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "GameContentRegistry", menuName = "Overbreach/Game Content Registry")]
    public class GameContentRegistry : ScriptableObject
    {
        public CharacterClassData[] AllClasses;
        public TowerData[]          AllTowers;
        public MinionData[]         AllUnits;
    }
}
