using Normal.Realtime.Serialization;

namespace Models
{
    [RealtimeModel]
    public partial class AuthorityRecord
    {
        [RealtimeProperty(1, true)] private int _client;
    }

    [RealtimeModel]
    public partial class LobbyModel
    {
        [RealtimeProperty(1, true, true)]
        private RealtimeDictionary<LobbyPlayerModel> _players;

        [RealtimeProperty(2, true)]
        private Normal.Realtime.Collections.StringKeyDictionary<AuthorityRecord> _authority;
    }
}
