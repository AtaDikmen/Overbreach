using Normal.Realtime.Serialization;

namespace Models
{
    [RealtimeModel]
    public partial class EconomyModel
    {
        [RealtimeProperty(1, true, true)]
        private int _blueTeamGold;

        [RealtimeProperty(2, true, true)]
        private int _redTeamGold;

        [RealtimeProperty(3, true)]
        private RealtimeDictionary<MatchXpModel> _bonusXp;
    }

    [RealtimeModel]
    public partial class MatchXpModel
    {
        [RealtimeProperty(1, true)] private int _total;
    }
}
