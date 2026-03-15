namespace Models
{
    [RealtimeModel]
    public partial class MatchStateModel
    {
        [RealtimeProperty(1, true, true)]
        private int _matchStateID;

        [RealtimeProperty(2, false, true)]
        private float _stateStartTime; // Geri sayımlar (Warmup vs.) için referans zaman

        [RealtimeProperty(3, true, true)]
        private int _winningTeamID; // Maç bittiğinde kazanan takım
    }
}
