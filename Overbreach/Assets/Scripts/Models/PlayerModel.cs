namespace Models
{
    [RealtimeModel]
    public partial class PlayerModel
    {
        [RealtimeProperty(1, true, true)]
        private int _teamID;

        [RealtimeProperty(2, true)]   private int                 _heroState;
        [RealtimeProperty(3, true)]   private UnityEngine.Vector3 _gateStart;
        [RealtimeProperty(4, true)]   private UnityEngine.Vector3 _gateEnd;
        [RealtimeProperty(5, true)]   private double              _gateExpiry;
        [RealtimeProperty(6, true)]   private int                 _gateSocket;
        [RealtimeProperty(7, true)]   private float               _gateShield;
        [RealtimeProperty(8, true)]   private int                 _dragonAction;
        [RealtimeProperty(9, true)]   private int                 _markedEnemy;
        [RealtimeProperty(10, true)]  private UnityEngine.Vector3 _bannerPosition;
        [RealtimeProperty(11, true)]  private float               _bannerRadius;
        [RealtimeProperty(12, true)]  private double              _bannerEnd;
        [RealtimeProperty(13, true)]  private double              _breathEnd;
        [RealtimeProperty(14, false)] private UnityEngine.Vector3 _breathVector;
        [RealtimeProperty(15, true)]  private int                 _rageStage;
    }
}
