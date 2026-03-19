namespace Enums
{
    public enum MinionType
    {
        Fighter = 1,
        Mage    = 2,
        Golem   = 3
    }

    public enum MinionAttackType
    {
        Melee,
        Ranged
    }

    public enum MinionCategory
    {
        Wave,   // koridorda sürekli olarak spawnlanan minionlar
        Special // WarLord üzerinden spawnlanan özel tipteki minionlar
    }
}
