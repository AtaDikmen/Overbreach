using System.Collections.Generic;
using UnityEngine;

namespace Core.Managers
{
    public class MatchStatisticManager : MonoBehaviour
    {
        // K/D/A verileri için basit bir veri sınıfı
        public class PlayerStats
        {
            public int Kills;
            public int Deaths;
            public int Assists;
        }

        // Oyuncuların (ClientID) istatistiklerini tutan sözlük
        private Dictionary<uint, PlayerStats> _playerStats = new Dictionary<uint, PlayerStats>();

        private void OnEnable()
        {
            // "Kim Kimi Öldürdü" eventlerini dinlemeliyiz.
            // GameplayEvents.OnPlayerKilled += RecordPlayerKill; // (İleride eklenecek KDA eventi)
        }

        private void OnDisable()
        {
            // GameplayEvents.OnPlayerKilled -= RecordPlayerKill;
        }

        public PlayerStats GetStatsForPlayer(uint clientID)
        {
            if(_playerStats.TryGetValue(clientID, out var stats))
                return stats;

            return new PlayerStats(); // Bulunamazsa 0/0/0 döner
        }
    }
}
