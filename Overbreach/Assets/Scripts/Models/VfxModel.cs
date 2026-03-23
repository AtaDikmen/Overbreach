using UnityEngine;

namespace Models
{
    [RealtimeModel]
    public partial class VfxModel
    {
        [RealtimeProperty(1, true, true)]
        private int _triggerCounter;

        [RealtimeProperty(2, true, false)]
        private int _vfxTypeId;

        [RealtimeProperty(3, true, false)]
        private Vector3 _position;

        [RealtimeProperty(4, true, false)]
        private Quaternion _rotation;

        [RealtimeProperty(5, true, true)]
        private int _attachedEntityId;

        [RealtimeProperty(6, true, true)]
        private int _stopTriggerCounter;

        [RealtimeProperty(7, true, true)]
        private int _stopVfxTypeId;

        [RealtimeProperty(8, true, true)]
        private int _stopEntityId;
    }
}
