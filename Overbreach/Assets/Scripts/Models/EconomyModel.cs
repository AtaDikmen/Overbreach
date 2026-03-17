namespace Models
{
    [RealtimeModel]
    public partial class EconomyModel
    {
        [RealtimeProperty(1, true, true)] 
        private int _blueTeamGold;

        [RealtimeProperty(2, true, true)] 
        private int _redTeamGold;
    }
}
