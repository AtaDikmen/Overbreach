namespace Enums
{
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
