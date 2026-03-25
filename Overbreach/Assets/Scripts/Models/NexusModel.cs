namespace Models
{
    [RealtimeModel]
    public partial class NexusModel
    {
        [RealtimeProperty(1, true, true)] 
        private uint _team;
    }
}
