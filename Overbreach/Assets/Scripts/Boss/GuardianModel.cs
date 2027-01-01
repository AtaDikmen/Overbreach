namespace Boss
{
    [RealtimeModel]
    public partial class GuardianModel
    {
        [RealtimeProperty(1, true)] private int                 _target;
        [RealtimeProperty(2, true)] private int                 _phase;
        [RealtimeProperty(3, true)] private double              _until;
        [RealtimeProperty(4, true)] private UnityEngine.Vector3 _impact;
        [RealtimeProperty(5, true)] private int                 _attack;
        [RealtimeProperty(6, true)] private float               _windup;
        [RealtimeProperty(7, true)] private int                 _sequence;
    }
}
