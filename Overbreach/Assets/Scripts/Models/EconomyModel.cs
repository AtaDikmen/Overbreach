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

        [RealtimeProperty(4, true)]
        private int _paidSeconds;

        [RealtimeProperty(5, true)]
        private bool _funded;
    }

    [RealtimeModel]
    public partial class MatchXpModel
    {
        [RealtimeProperty(1, true)] private int _total;
    }
}
