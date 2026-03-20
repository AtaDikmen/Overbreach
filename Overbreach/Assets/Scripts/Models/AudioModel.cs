using UnityEngine;

namespace Models
{
    [RealtimeModel]
    public partial class AudioModel
    {
        [RealtimeProperty(1, true, true)]
        private int _playTriggerCounter;

        [RealtimeProperty(2, true, true)]
        private int _stopTriggerCounter;

        [RealtimeProperty(3, true, false)]
        private int _soundTypeId;

        [RealtimeProperty(4, true, false)]
        private Vector3 _position;

        [RealtimeProperty(5, true, false)]
        private int _attachedEntityId;
    }
}
