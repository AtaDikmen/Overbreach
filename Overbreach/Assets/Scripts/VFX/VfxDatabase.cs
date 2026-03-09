using System.Collections.Generic;
using Classes;
using Enums;
using UnityEngine;

namespace VFX
{
    [CreateAssetMenu(fileName = "VfxDatabase", menuName = "Overbreach/Vfx Database")]
    public class VfxDatabase : ScriptableObject
    {
        [SerializeField] private List<VfxEntry> entries;

        private Dictionary<VfxType, VfxEntry> _lookup;

        public void Initialize()
        {
            _lookup = new Dictionary<VfxType, VfxEntry>();
            foreach(var entry in entries)
                _lookup.TryAdd(entry.Type, entry);
        }

        public VfxEntry GetEntry(VfxType type)
        {
            if(_lookup == null) Initialize();

            if(_lookup != null && _lookup.TryGetValue(type, out var entry))
                return entry;

            Debug.LogWarning($"[VfxDatabase] VFX Type not found: {type}");
            return default;
        }
    }
}
