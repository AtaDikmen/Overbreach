namespace Models
{
    [RealtimeModel]
    public partial class NotificationModel
    {
        [RealtimeProperty(1, true, true)]
        private int _triggerCounter;

        [RealtimeProperty(2, true, false)]
        private int _notificationType;

        [RealtimeProperty(3, true, false)]
        private int _teamId;
    }
}
