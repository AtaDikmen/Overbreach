namespace Models
{
    [RealtimeModel]
    public partial class StatsModel
    {
        [RealtimeProperty(1, true, true)]
        private float _maxHealth;

        [RealtimeProperty(2, true, true)]
        private float _moveSpeed;

        [RealtimeProperty(3, true, true)]
        private float _attackDamage; // UI'da göstermek veya mermi oluştururken okumak için

        [RealtimeProperty(4, true, true)]
        private float _attackSpeed; // Animasyon hızı için önemli
    }
}
