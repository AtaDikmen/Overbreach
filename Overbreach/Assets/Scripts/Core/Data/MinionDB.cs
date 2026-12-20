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
            return allMinions.FirstOrDefault(m => m != null && m.Type == type);
        }

        // Both the host and the WarLord cards use the same ordered set of three slots.
        public List<MinionData> ResolveLoadout(string loadout)
        {
            const int capacity = 3;
            var selected = new List<MinionData>(capacity);
            if(string.IsNullOrEmpty(loadout)) return selected;
            foreach(string id in loadout.Split(','))
            {
                if(!id.StartsWith("unit_", System.StringComparison.Ordinal)) continue;
                var data = allMinions.Find(m => m != null && m.Category == MinionCategory.Special && m.MinionID == id);
                if(data == null || selected.Contains(data)) continue;
                selected.Add(data);
                if(selected.Count == capacity) break;
            }
            return selected;
        }

        public List<MinionData> GetSpecialMinions()
        {
            return allMinions.Where(m => m != null && m.Category == MinionCategory.Special).ToList();
        }
    }
}
