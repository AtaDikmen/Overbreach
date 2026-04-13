namespace Models
{
    // Tek bir oyuncunun lobi verisi
    [RealtimeModel]
    public partial class LobbyPlayerModel
    {
        [RealtimeProperty(1, true, true)]
        private string _playerName;

        [RealtimeProperty(2, true, true)]
        private int _teamID;

        [RealtimeProperty(3, true, true)]
        private int _classID;

        [RealtimeProperty(4, true, true)]
        private string _loadoutData; //Virgülle ayrılmış kule ve birlik ID'leri

        [RealtimeProperty(5, true, true)]
        private bool _isReady;
    }
}
