namespace Models
{
    [RealtimeModel]
    public partial class TowerNetworkModel
    {
        [RealtimeProperty(1, true, true)]
        private int _teamID;
    }
}
