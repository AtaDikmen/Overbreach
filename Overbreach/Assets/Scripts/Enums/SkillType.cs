namespace Enums
{
    public enum SkillType
    {
        Basic,
        Secondary,
        Ultimate,
        Mobility
    }

    public enum SkillTargetType
    {
        Instant,     // Anında kullanım (Kendine can basma, Warrior vuruşu vs.)
        Directional, // Yönlü (Okçu oku, düz giden yetenekler)
        AoE          // Alan etkili (Mage meteor vs.)
    }
}
