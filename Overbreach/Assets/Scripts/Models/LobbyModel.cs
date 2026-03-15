using Normal.Realtime.Serialization;

namespace Models
{
    [RealtimeModel]
    public partial class LobbyModel
    {
        [RealtimeProperty(1, true, true)]
        private RealtimeDictionary<LobbyPlayerModel> _players;
    }
}