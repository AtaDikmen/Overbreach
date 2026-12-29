namespace Models
{
    [RealtimeModel]
    public partial class HealthModel
    {
        [RealtimeProperty(1, true, true)]
        private float _currentHealth;

        [RealtimeProperty(2, true, true)]
        private float _maxHealth;

        [RealtimeProperty(3, true, true)]
        private bool _isDead;

        [RealtimeProperty(4, true, true)]
        private float _incomingDamageAmount;

        [RealtimeProperty(5, true, true)]
        private int _damageTrigger;

        [RealtimeProperty(6, true, true)]
        private int _entityID;

        [RealtimeProperty(7, true, true)]
        private string _elimination;
    }
}
