namespace NetworkModels
{
    [RealtimeModel]
    public partial class CombatModel
    {
        // Saldırılan Hedefin Normcore Client ID'si
        [RealtimeProperty(1, true, true)] 
        private int _targetClientID;

        // Hasar Miktarı
        [RealtimeProperty(2, true, true)] 
        private float _damageAmount;

        // Saldırı Tipi (0: Normal, 1: Kritik, 2: Skill vs.)
        [RealtimeProperty(3, true, true)] 
        private int _damageType;

        // Tetikleyici (Bu sayı her değiştiğinde yeni bir saldırı var demektir)
        [RealtimeProperty(4, true, true)] 
        private int _attackTrigger;
    }
}
