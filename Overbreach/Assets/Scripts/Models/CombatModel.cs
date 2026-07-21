namespace Models
{
    [RealtimeModel]
    public partial class CombatModel
    {
        [RealtimeProperty(1, false, true)]
        private int _attackerEntityID;

        [RealtimeProperty(2, false, true)]
        private int _targetEntityID;

        [RealtimeProperty(3, false, true)]
        private float _damageAmount;

        [RealtimeProperty(4, false, true)]
        private bool _isCritical;

        [RealtimeProperty(5, false, true)]
        private int _attackTrigger;
        
        [RealtimeProperty(6, false, true)]
        private int _damageType;
    }
}
