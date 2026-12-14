namespace Models
{
    [RealtimeModel]
    public partial class MatchStateModel
    {
        [RealtimeProperty(1, true, true)]
        private int _matchStateID;

        // Room.time is Unix time. Retire the old float property (2) to keep sub-second precision.
        [RealtimeProperty(4, true, true)]
        private double _stateStartTime;

        [RealtimeProperty(3, true, true)]
        private int _winningTeamID; // Maç bittiğinde kazanan takım
    }
}
