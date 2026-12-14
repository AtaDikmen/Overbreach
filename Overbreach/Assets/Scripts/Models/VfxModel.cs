using Normal.Realtime.Serialization;
using UnityEngine;

namespace Models
{
    [RealtimeModel]
    public partial class VfxModel
    {
        // IDs 1-8 were used by the old single-event counters.
        [RealtimeProperty(9, true)]
        private RealtimeDictionary<VfxEventModel> _events;
    }

    [RealtimeModel]
    public partial class VfxEventModel
    {
        [RealtimeProperty(1, true)] private int        _typeId;
        [RealtimeProperty(2, true)] private Vector3    _position;
        [RealtimeProperty(3, true)] private Quaternion _rotation;
        [RealtimeProperty(4, true)] private int        _entityId;
        [RealtimeProperty(5, true)] private bool       _stop;
        [RealtimeProperty(6, true)] private Vector3    _arcEnd;
        [RealtimeProperty(7, true)] private int        _bounce;
        [RealtimeProperty(8, true)] private Vector3    _scale;
    }
}
