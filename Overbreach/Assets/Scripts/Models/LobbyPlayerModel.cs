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

        [RealtimeProperty(6, true)]
        private bool _spawned;

        [RealtimeProperty(7, true)]
        private string _key;

        [RealtimeProperty(8, true)]
        private string _proof;

        [RealtimeProperty(9, true)]
        private int _participant;

        [RealtimeProperty(10, true)]
        private bool _loaded;
    }
}
