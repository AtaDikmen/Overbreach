namespace Models
{
    [RealtimeModel]
    public partial class MinionModel
    {
        // Havuz (Pool) için hayati özellik: Obje şu an sahnede aktif mi?
        [RealtimeProperty(1, true, true)] private bool _isActive;
        
        // Temel veriler
        [RealtimeProperty(2, true, true)] private float _health;
        [RealtimeProperty(3, true, true)] private uint  _state; // MinionState olarak cast edilecek
        [RealtimeProperty(4, true, true)] private uint  _team;  // Team olarak cast edilecek
        [RealtimeProperty(5, true, true)] private uint  _lane;  // LaneType olarak cast edilecek
    }
}
