namespace Models
{
    [RealtimeModel]
    public partial class MinionModel
    {
        [RealtimeProperty(1, true, true)]
        private bool _isActive;

        [RealtimeProperty(2, true, true)]
        private float _health;

        [RealtimeProperty(3, true, true)]
        private uint _state;

        [RealtimeProperty(4, true, true)]
        private uint _team;

        [RealtimeProperty(5, true, true)]
        private uint _lane;

        // İstemcilerin mermiyi kime atacağını bilmesi için
        [RealtimeProperty(6, true, true)]
        private int _targetEntityID;

        [RealtimeProperty(7, true, true)]
        private uint _healPulse;
    }
}
