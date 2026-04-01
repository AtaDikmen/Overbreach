using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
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

        private struct VfxRequest
        {
            public bool       IsStopRequest;
            public VfxType    Type;
            public Vector3    Position;
            public Quaternion Rotation;
            public int        AttachedEntityId;
        }

        private Queue<VfxRequest>       _requestQueue = new Queue<VfxRequest>();
        private bool                    _isProcessing = false;
        private CancellationTokenSource _cts;

        [Inject]
        public void Construct(VfxPoolManager poolManager)
        {
            _poolManager = poolManager;
        }

        protected void Awake()
        {
            _cts = new CancellationTokenSource();
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }

        // --- SENDER ---
        public void BroadcastVfx(VfxType type, Vector3 pos, Quaternion rot, int attachedEntityId = 0)
        {
            if(model == null) return;

            _requestQueue.Enqueue(new VfxRequest
                                  {
                                      IsStopRequest    = false,
                                      Type             = type,
                                      Position         = pos,
                                      Rotation         = rot,
                                      AttachedEntityId = attachedEntityId
                                  });

            ProcessQueueAsync(_cts.Token).Forget();
        }

        public void BroadcastStopVfx(VfxType type, int attachedEntityId)
        {
            if(model == null) return;

            _requestQueue.Enqueue(new VfxRequest
                                  {
                                      IsStopRequest    = true,
                                      Type             = type,
                                      AttachedEntityId = attachedEntityId
                                  });

            ProcessQueueAsync(_cts.Token).Forget();
        }

        private async UniTaskVoid ProcessQueueAsync(CancellationToken token)
        {
            if(_isProcessing) return;
            _isProcessing = true;

            while(_requestQueue.Count > 0)
            {
                if(token.IsCancellationRequested || model == null) break;

                var request = _requestQueue.Dequeue();

                if(request.IsStopRequest)
                {
                    model.stopVfxTypeId = (int)request.Type;
                    model.stopEntityId  = request.AttachedEntityId;
                    model.stopTriggerCounter++;
                }
                else
                {
                    model.vfxTypeId        = (int)request.Type;
                    model.position         = request.Position;
                    model.rotation         = request.Rotation;
                    model.attachedEntityId = request.AttachedEntityId;
                    model.triggerCounter++;
                }

                await UniTask.Delay(50, cancellationToken: token);
            }

            _isProcessing = false;
        }

        // --- RECEIVER (Alıcı Kısmı) ---
        protected override void OnRealtimeModelReplaced(VfxModel previousModel, VfxModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.triggerCounterDidChange     -= OnTriggerChanged;
                previousModel.stopTriggerCounterDidChange -= OnStopTriggerChanged;
            }

            if(currentModel != null)
            {
                currentModel.triggerCounterDidChange     += OnTriggerChanged;
                currentModel.stopTriggerCounterDidChange += OnStopTriggerChanged;
            }
        }

        private void OnTriggerChanged(VfxModel currentModel, int value)
        {
            _poolManager.PlayVfx((VfxType)currentModel.vfxTypeId, currentModel.position, currentModel.rotation, currentModel.attachedEntityId);
        }

        private void OnStopTriggerChanged(VfxModel currentModel, int value)
        {
            _poolManager.StopVfx((VfxType)currentModel.stopVfxTypeId, currentModel.stopEntityId);
        }
    }
}
