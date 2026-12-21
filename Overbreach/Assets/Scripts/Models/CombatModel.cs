using Normal.Realtime.Serialization;

namespace Models
{
    [RealtimeModel]
    public partial class CombatModel
    {
        // IDs 1-6 belonged to the old single-hit snapshot.
        [RealtimeProperty(7, true)]
        private RealtimeDictionary<CombatHitModel> _hits;
    }

    [RealtimeModel]
    public partial class CombatHitModel
    {
        [RealtimeProperty(1, true)] private int                 _attackerEntityID;
        [RealtimeProperty(2, true)] private int                 _targetEntityID;
        [RealtimeProperty(3, true)] private float               _damageAmount;
        [RealtimeProperty(4, true)] private bool                _isCritical;
        [RealtimeProperty(5, true)] private int                 _damageType;
        [RealtimeProperty(6, true)] private UnityEngine.Vector3 _destination;
    }
}
