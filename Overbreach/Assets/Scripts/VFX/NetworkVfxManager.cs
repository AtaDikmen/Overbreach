using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace VFX
{
    public class NetworkVfxManager : RealtimeComponent<VfxModel>
    {
        private VfxPoolManager _poolManager;

        [Inject]
        public void Construct(VfxPoolManager poolManager)
        {
            _poolManager = poolManager;
        }

        // --- SENDER
        public void BroadcastVfx(VfxType type, Vector3 pos, Quaternion rot, int attachedEntityId = 0)
        {
            if (model == null) return;

            model.vfxTypeId        = (int)type;
            model.position         = pos;
            model.rotation         = rot;
            model.attachedEntityId = attachedEntityId;
            
            model.triggerCounter++;
        }

        // --- RECEIVER
        protected override void OnRealtimeModelReplaced(VfxModel previousModel, VfxModel currentModel)
        {
            if (previousModel != null)
                previousModel.triggerCounterDidChange -= OnTriggerChanged;

            if (currentModel != null)
                currentModel.triggerCounterDidChange += OnTriggerChanged;
        }

        private void OnTriggerChanged(VfxModel model, int value)
        {
            // Pool Manager'a işi devret
            _poolManager.PlayVfx((VfxType)model.vfxTypeId, model.position, model.rotation, model.attachedEntityId);
        }
    }
}