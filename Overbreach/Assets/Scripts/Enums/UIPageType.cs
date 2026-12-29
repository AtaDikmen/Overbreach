namespace Enums
{
    public enum UIPageType
    {
        MainMenu,
        Lobby,
        Settings,
        PlayerHUD,
        EndGame,
        Login,
        UserProfile,
        Loadout,
        FieldGuide,
    }

    public enum UIModalType
    {
        Confirm,
        TowerSelection,
        TowerUpgrade,
        WarLord,
        Quit,
        ConnectRoom,
        VersionCheck,
        Suggestion,
    }

    public enum UIPopUpType
    {
        Notification,
        Narrator
    }

    public enum NotificationType
    {
        None                = 0,
        TowerDestroyed      = 1,
        GolemSpawned        = 2,
        HealerDroneSpawned  = 3,
        CaraxesSpawned      = 4,
        CommanderSpawned    = 5,
        SharpshooterSpawned = 6,
        AssassinSpawned     = 7,
        BerserkerSpawned    = 8,
    }
}
