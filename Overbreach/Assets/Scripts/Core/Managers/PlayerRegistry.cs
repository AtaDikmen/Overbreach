using System.Collections.Generic;
using Character;

namespace Core.Managers
{
    /// <summary>
    /// Sahnedeki sadece aktif oyuncuları tutan, ultra hızlı erişim sağlayan kayıt sistemi.
    /// GetComponent maliyetlerini sıfırlamak için doğrudan CharacterCore referanslarını tutar.
    /// </summary>
    public static class PlayerRegistry
    {
        private readonly static List<CharacterCore> _players = new List<CharacterCore>();

        public static IReadOnlyList<CharacterCore> Players => _players;

        internal static CharacterCore LocalPlayer
        {
            get
            {
                foreach(var player in _players)
                    if(player && player.IsInitialized && player.RealtimeView.isOwnedLocallySelf)
                        return player;
                return null;
            }
        }

        public static void Register(CharacterCore player)
        {
            if(player == null || _players.Contains(player)) return;
            _players.Add(player);
        }

        public static void Unregister(CharacterCore player)
        {
            if(player == null) return;
            _players.Remove(player);
        }
    }
}
