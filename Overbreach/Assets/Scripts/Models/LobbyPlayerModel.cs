namespace Models
{
    [RealtimeModel(createMetaModel: true)]
    public partial class LobbyPlayerModel
    {
        [RealtimeProperty(1, true, true)]
        private string _playerName;

        [RealtimeProperty(2, true, true)]
        private int _teamID;

        [RealtimeProperty(3, true, true)]
        private int _classID;

        [RealtimeProperty(4, true, true)]
        private string _loadoutData;

        [RealtimeProperty(5, true, true)]
        private bool _isReady;

        [RealtimeProperty(6, true, true)]
        private int _botDifficulty;
    }
}
