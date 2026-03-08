namespace Character.Network
{
    [RealtimeModel]
    public partial class CharacterAimModel
    {
        [RealtimeProperty(1, false, true)]
        private float _aimPitch;
    }
}
