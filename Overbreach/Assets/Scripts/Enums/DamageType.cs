namespace Enums
{
    public enum DamageType : byte
    {
        Default       = 0, // Belirtilmemiş / Standart Hasar
        BasicAttack   = 1, // Sol tık normal vuruş (Yük biriktirir, On-Hit tetikler)
        SkillArea     = 2, // Meteor, Bomba gibi alan hasarları
        SkillTargeted = 3, // Hedefe kitlenen veya tekil yetenek hasarı
        DoT           = 4, // Zamanla alınan hasar (Zehir, Kanama - On-Hit tetiklemez)
        Detonation    = 5, // Biriken pasif yüklerin patlama hasarı
        TrueDamage    = 6, // İleride lazım olur: Zırhı (Armor) yok sayan net (True) hasar
        Ice           = 7, // Buz hasarı (Yavaşlatır)
        Fire          = 8, // Ateş hasarı (Yakma efekti)
        Heal          = 9,
        Guard         = 10,
        Brambles      = 11,
        Swap          = 12,
        Burn          = 15,
        Knockback     = 14,
        Intervene     = 16,
        TowerBlocked  = 17,
    }
}
