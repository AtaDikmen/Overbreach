using System;
using System.Collections.Generic;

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
        public int   TargetEntityID; // Vurulan objenin Unique ID'si (Bizim ürettiğimiz)
        public float Damage;         // Hasar miktarı
        public int   DamageType;     // 0: Physical, 1: Magical vs.
        public bool  IsCritical;     // Kritik vuruş mu?
    }
}
