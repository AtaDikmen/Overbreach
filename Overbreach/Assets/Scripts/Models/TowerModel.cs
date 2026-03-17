namespace Models
{
    [RealtimeModel]
    public partial class TowerModel
    {
        [RealtimeProperty(1, true, true)]
        private int _teamID;

        [RealtimeProperty(2, true, true)]
        private int _level;
    }
}
