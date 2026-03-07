namespace Enums
{
    public enum StatModType
    {
        Flat        = 100, // Düz ekleme (Örn: +10)
        PercentAdd  = 200, // Toplam yüzde (Örn: Base + %10 + %20)
        PercentMult = 300  // Çarpımsal yüzde (Nadir kullanılır, çok güçlüdür)
    }
}
