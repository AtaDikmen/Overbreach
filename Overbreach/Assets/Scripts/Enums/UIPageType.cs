namespace Enums
{
    public enum UIPageType
    {
        MainMenu,
        Lobby,
        Settings,
        PlayerHUD,
        EndGame,
    }

    public enum UIModalType
    {
        Confirm,
        TowerSelection,
        TowerUpgrade,
        WarLord
    }

    public enum UIPopUpType
    {
        Notification,
        Narrator
    }

    public enum NotificationType
    {
        None             = 0,
        TowerDestroyed   = 1,
        GolemSpawned     = 2,
        ResourceCaptured = 3
    }
}
