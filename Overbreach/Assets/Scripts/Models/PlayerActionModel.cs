namespace Models
{
    [RealtimeModel]
    public partial class PlayerActionModel
    {
        [RealtimeProperty(1, true, true)]
        private int _actionTypeID; // Örn: 1=BuildTower

        [RealtimeProperty(2, true, true)]
        private int _targetNetworkID; // Hedef Soket ID

        [RealtimeProperty(3, true, true)]
        private int _extraData; // Örn: Hangi TowerType kurulacak?

        [RealtimeProperty(4, true, true)]
        private int _actionTrigger; // Değişimi ağda tetikler
    }
}
