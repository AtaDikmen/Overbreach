namespace Models
{
    [RealtimeModel]
    public partial class TowerModel
    {
        [RealtimeProperty(1, true, true)]
        private int _teamID;

        [RealtimeProperty(2, true, true)]
        private int _level;

        [RealtimeProperty(3, true, true)]
        private int _socketID;

        [RealtimeProperty(4, true, true)]
        private int _towerTypeID;

        [RealtimeProperty(5, true, true)]
        private int _targetEntityID;

        [RealtimeProperty(6, true, true)]
        private int _shotSequence;
    }
}
