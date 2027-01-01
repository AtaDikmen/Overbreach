using System.Collections.Generic;
using Models;
using Normal.Realtime;
using UnityEngine;

namespace Core.Managers
{
    // Lifetime follows the persistent lobby model, including the transition to Game.
    internal sealed class MatchAuthorityManager
    {
        private const           string                                      Key            = "match";
        internal const          float                                       TimeoutSeconds = 15f;
        private readonly static Dictionary<Realtime, MatchAuthorityManager> Rooms          = new();
        private                 LobbyModel                                  _session;
        private                 bool                                        _pending;
        internal                int                                         Leader { get; private set; } = -1;

        internal static bool IsHost(Realtime room) =>
            room && room.connected && Rooms.TryGetValue(room, out var authority) &&
            authority.Leader >= 0 && authority.Leader == room.clientID;

        internal static bool Claim(Realtime room, RealtimeView view)
        {
            if(!IsHost(room) || !view || view.realtime != room) return false;
            if(!view.isOwnedLocallySelf && view.ownerIDSelf == -1)
                view.RequestOwnershipOfSelfAndChildren();
            return view.isOwnedLocallySelf;
        }

        internal void Reset(Realtime room)
        {
            if(_session == null) return;
            if(!ReferenceEquals(room, null) && Rooms.TryGetValue(room, out var current) && current == this)
                Rooms.Remove(room);
            Leader   = -1;
            _session = null;
            _pending = false;
        }

        internal static int Candidate(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> roster, bool requireSpawn)
        {
            int best = -1;
            foreach(var pair in roster)
                if(!LobbyManager.IsBot(pair.Key) && (!requireSpawn || pair.Value.spawned) && pair.Key <= int.MaxValue &&
                   (best < 0 || pair.Key < best))
                    best = (int)pair.Key;
            return best;
        }

        internal bool Tick(Realtime room, LobbyModel session, bool requireSpawn)
        {
            if(_session != session)
            {
                Reset(room);
                _session    = session;
                Rooms[room] = this;
            }

            int before = Leader;
            if(room.room.offlineMode)
                Leader = room.clientID;
            else
            {
                // Inserts/removals are transactional. Never grant authority on an optimistic local write.
                var  records = session.authority;
                bool exists  = records.TryGetValue(Key, out var record);
                Leader = exists && record.client >= 0 && !LobbyManager.IsBot((uint)record.client) &&
                         session.players.TryGetValue((uint)record.client, out _) ? record.client : -1;
                if(Leader < 0 && !_pending && Candidate(session.players, requireSpawn) == room.clientID)
                {
                    _pending = true;

                    void Completed(bool accepted)
                    {
                        if(_session == session) _pending = false;
                    }

                    // A stale key is never overwritten. Concurrent removal/insertion losers reread the server state.
                    if(exists) records.Remove(Key, Completed);
                    else records.Insert(Key, new AuthorityRecord { client = room.clientID }, Completed);
                }
            }
            if(before == Leader) return false;
            Debug.Log($"[Authority] {before} -> {Leader} (local {room.clientID})");
            return true;
        }
    }
}
