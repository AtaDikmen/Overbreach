namespace Models
{
    [RealtimeModel]
    public partial class CombatModel
    {
        [RealtimeProperty(1, true, true)]
        private string _encodedHitData;

        [RealtimeProperty(2, true, true)]
        private int _attackTrigger;
    }
}
