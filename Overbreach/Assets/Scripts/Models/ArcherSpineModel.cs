namespace Models
{
    [RealtimeModel]
    public partial class ArcherSpineModel
    {
        [RealtimeProperty(1, true, true)]
        private bool _isAiming;
    }
}
