namespace Models
{
    [RealtimeModel]
    public partial class PlayerNetworkModel
    {
        [RealtimeProperty(1, true, true)]
        private int _teamID;
    }
}
