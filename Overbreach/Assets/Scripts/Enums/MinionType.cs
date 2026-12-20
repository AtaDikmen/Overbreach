namespace Enums
{
    //Fighter ve Mage 30 saniyede bir 3'erli olarak 6 kişilik gruplar halinde koridora yönelir
    public enum MinionType
    {
        Fighter = 1,
        Mage    = 2,
        Golem   = 3,
        Healer = 4,
        Caraxes = 5,
        Commander = 6,
        Sharpshooter = 7,
        Assassin = 8,
        Berserker = 9,
    }

    public enum MinionAttackType
    {
        None,
        Melee,
        Ranged,
        AoE,
    }

    public enum MinionCategory
    {
        Wave,   // koridorda sürekli olarak spawnlanan minionlar
        Special // WarLord üzerinden spawnlanan özel tipteki minionlar
    }
}
