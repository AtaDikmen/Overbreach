using System;
using System.Collections.Generic;
using Enums;

namespace Classes
{
    [Serializable]
    public class AttackPacket
    {
        public int                 AttackerID; // Saldıranın ID'si (Loglama için)
        public List<CombatHitData> Hits;       // O karedeki tüm vuruşlar
    }

    [Serializable]
    public struct CombatHitData
    {
        public int        TargetEntityID; // Vurulan objenin Unique ID'si 
        public float      Damage;         // Hasar miktarı
        public DamageType DamageType;     // Hasarın kaynağı/türü
        public bool       IsCritical;     // Kritik vuruş mu?
    }
}
