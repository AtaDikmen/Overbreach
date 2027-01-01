using Normal.Realtime.Serialization;

namespace Models
{
    [RealtimeModel]
    public partial class ReinforcementOrder
    {
        [RealtimeProperty(1, true)] private int _team;
        [RealtimeProperty(2, true)] private int _type;
        [RealtimeProperty(3, true)] private int _lane;
        [RealtimeProperty(4, true)] private int _cost;
    }

    [RealtimeModel]
    public partial class MatchSeat
    {
        [RealtimeProperty(1, true)]  private string _key;
        [RealtimeProperty(2, true)]  private string _name;
        [RealtimeProperty(3, true)]  private int    _team;
        [RealtimeProperty(4, true)]  private int    _hero;
        [RealtimeProperty(5, true)]  private string _loadout;
        [RealtimeProperty(6, true)]  private int    _controller;
        [RealtimeProperty(7, true)]  private int    _position;
        [RealtimeProperty(8, true)]  private int    _kills;
        [RealtimeProperty(9, true)]  private int    _deaths;
        [RealtimeProperty(10, true)] private int    _assists;
        [RealtimeProperty(11, true)] private int    _lastOrder;
    }

    [RealtimeModel]
    public partial class SummonTimer
    {
        [RealtimeProperty(1, true)] private double _until;
    }

    [RealtimeModel]
    public partial class MatchStateModel
    {
        [RealtimeProperty(1, true, true)]
        private int _matchStateID;

        [RealtimeProperty(5, true)] private int                                    _waveStep;
        [RealtimeProperty(6, true)] private RealtimeDictionary<ReinforcementOrder> _orders;
        [RealtimeProperty(7, true)] private uint                                   _nextOrder;

        // Zero means no client has restored the current simulation yet.
        [RealtimeProperty(8, true)] private int _simulationOwnerPlusOne;

        [RealtimeProperty(9, true)]  private string                        _matchToken;
        [RealtimeProperty(10, true)] private RealtimeDictionary<MatchSeat> _seats;

        [RealtimeProperty(11, true)] private RealtimeDictionary<SummonTimer> _cooldowns;

        // Room.time is Unix time. Retire the old float property (2) to keep sub-second precision.
        [RealtimeProperty(4, true, true)]
        private double _stateStartTime;

        [RealtimeProperty(3, true, true)]
        private int _winningTeamID; // Maç bittiğinde kazanan takım
    }
}
