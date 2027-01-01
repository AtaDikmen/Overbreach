using System.Collections.Generic;
using Character;
using UnityEngine;

namespace Core.Managers
{
    public class MatchStatisticManager : MonoBehaviour
    {
        public class PlayerStats
        {
            public int Kills;
            public int Deaths;
            public int Assists;
        }

        [System.Serializable]
        internal class Elimination
        {
            public int       Sequence;
            public int       Killer;
            public List<int> Helpers = new();
        }

        internal sealed class DamageHistory
        {
            private const    float                  AssistWindow = 10f;
            private readonly Dictionary<int, float> _hits        = new();
            private          int                    _sequence;

            public DamageHistory(string previousReport = null)
            {
                // A migrated bot must keep emitting sequence numbers above the last observed kill.
                if(!string.IsNullOrEmpty(previousReport))
                    _sequence = JsonUtility.FromJson<Elimination>(previousReport)?.Sequence ?? 0;
            }

            public void Hit(int attacker, float now)
            {
                if(attacker >= 0) _hits[attacker] = now;
            }

            public string Finish(int killer, float now)
            {
                var report = new Elimination { Sequence = ++_sequence, Killer = killer };
                foreach(var hit in _hits)
                    if(hit.Key != killer && now - hit.Value <= AssistWindow)
                        report.Helpers.Add(hit.Key);
                _hits.Clear();
                return JsonUtility.ToJson(report);
            }
        }

        private readonly Dictionary<uint, PlayerStats> _playerStats  = new();
        private readonly Dictionary<int, int>          _lastSequence = new();

        private void OnEnable()  => HealthController.PlayerEliminated += Record;
        private void OnDisable() => HealthController.PlayerEliminated -= Record;

        private void Record(int victim, string json)
        {
            if(string.IsNullOrEmpty(json)) return;
            var report = JsonUtility.FromJson<Elimination>(json);
            if(report == null || report.Sequence <= _lastSequence.GetValueOrDefault(victim)) return;
            _lastSequence[victim] = report.Sequence;
            GetStatsForPlayer((uint)victim).Deaths++;
            if(report.Killer >= 0 && report.Killer != victim)
                GetStatsForPlayer((uint)report.Killer).Kills++;
            if(report.Helpers == null) return;
            foreach(int helper in report.Helpers)
                if(helper >= 0 && helper != victim && helper != report.Killer)
                    GetStatsForPlayer((uint)helper).Assists++;
        }

        public PlayerStats GetStatsForPlayer(uint clientID)
        {
            if(!_playerStats.TryGetValue(clientID, out var stats))
                _playerStats[clientID] = stats = new PlayerStats();
            return stats;
        }
    }
}
