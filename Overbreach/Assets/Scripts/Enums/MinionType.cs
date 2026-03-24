namespace Enums
{
    //Fighter ve Mage 30 saniyede bir 3'erli olarak 6 kişilik gruplar halinde koridora yönelir
    public enum MinionType
    {
        Fighter = 1,
        Mage    = 2,
        Golem   = 3,
        Healer = 4,
    }

    public enum MinionAttackType
    {
        Melee,
        Ranged,
        None
    }

    public enum MinionCategory
    {
        Wave,   // koridorda sürekli olarak spawnlanan minionlar
        Special // WarLord üzerinden spawnlanan özel tipteki minionlar
    }
}
