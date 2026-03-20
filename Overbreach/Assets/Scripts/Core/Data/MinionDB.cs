using System.Collections.Generic;
using System.Linq;
using Enums;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "MinionDB", menuName = "Overbreach/Database/Minion DB")]
    public class MinionDB : ScriptableObject
    {
        [SerializeField] private List<MinionData> allMinions;

        public MinionData GetMinionData(MinionType type)
        {
            return allMinions.FirstOrDefault(m => m.Type == type);
        }

        // War Table UI sadece bu fonksiyonu çağırıp özel birlikleri dizecek!
        public List<MinionData> GetSpecialMinions()
        {
            return allMinions.Where(m => m.Category == MinionCategory.Special).ToList();
        }
    }
}
