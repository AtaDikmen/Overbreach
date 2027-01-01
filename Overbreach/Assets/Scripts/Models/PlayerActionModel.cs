using Normal.Realtime.Serialization;

namespace Models
{
    [RealtimeModel]
    public partial class PlayerOrder
    {
        [RealtimeProperty(1, true)] private int    _action;
        [RealtimeProperty(2, true)] private int    _target;
        [RealtimeProperty(3, true)] private int    _extra;
        [RealtimeProperty(4, true)] private double _sentAt;
        [RealtimeProperty(5, true)] private int    _client;
    }

    [RealtimeModel]
    public partial class PlayerActionModel
    {
        // IDs 1-4 belonged to the single trigger protocol.
        [RealtimeProperty(5, true)] private RealtimeDictionary<PlayerOrder> _pending;
        [RealtimeProperty(6, true)] private int                             _sequence;
    }
}
