namespace Enums
{
    public enum MatchState
    {
        Offline = 0,
        Lobby   = 1, // Oyuncular menüde. Takım, Sınıf seçimi ve Ready bekleniyor.
        Loading = 2, // Sahne yükleniyor (Loading Screen).
        Syncing = 3, // Sahne yüklendi, herkes karakterini Instantiate ediyor ve ReadyForGame sinyali bekleniyor.
        Warmup  = 4, // Herkes hazır! 10 Saniyelik geri sayım başladı.
        InGame  = 5, // Oyun Başladı!
        EndGame = 6  // Merkez yıkıldı.
    }
}
