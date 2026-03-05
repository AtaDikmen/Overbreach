namespace Character.Network
{
    [RealtimeModel]
    public partial class CharacterAimModel
    {
        [RealtimeProperty(1, true, true)]
        private float _aimPitch;
    }
}
