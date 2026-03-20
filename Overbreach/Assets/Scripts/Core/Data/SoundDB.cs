using System.Collections.Generic;
using Classes;
using Enums;
using Sortify;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "SoundDB", menuName = "Overbreach/Database/SoundDB")]
    public class SoundDB : ScriptableObject
    {
        [SerializeField] private List<SoundEntry> soundEntries;

        private Dictionary<SoundType, SoundEntry> _soundDict;

        public void Initialize()
        {
            _soundDict = new Dictionary<SoundType, SoundEntry>();
            foreach(var entry in soundEntries)
            {
                if(entry.Type == SoundType.None) continue;

                if(!_soundDict.TryAdd(entry.Type, entry))
                    Debug.LogWarning($"[SoundDB] Tekrar eden SoundType saptandı: {entry.Type}");
            }
        }

        public SoundEntry GetEntry(SoundType type)
        {
            return _soundDict.GetValueOrDefault(type);
        }

        [Button("Re-Initialize Dictionary")]
        public void ForceInit()
        {
            Initialize();
            Debug.Log("<color=green>[SoundDB]</color> Dictionary başarıyla yenilendi.");
        }
    }
}
