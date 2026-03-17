namespace Models
{
    [RealtimeModel]
    public partial class TowerSocketModel
    {
        [RealtimeProperty(1, true, true)]
        private int _teamID;

        [RealtimeProperty(2, true, true)]
        private int _towerTypeID;

        [RealtimeProperty(3, true, true)]
        private int _stateID;
    }
}
