using System;
using System.Collections.Generic;
using System.Threading;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using Models;
using Normal.Realtime;
using Stats;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(StatsController))]
    public class CombatBroadcaster : RealtimeComponent<CombatModel>
    {
        public delegate void DamageReceivedHandler(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType);

        public static event DamageReceivedHandler OnGlobalDamageEvent;
        public event        Action<CombatHitData> OnLocalHitCaused;

        private HealthController _myHealthController;
        private int              _lastTriggerValue = 0;

        private CancellationTokenSource _broadcastCts;

        private void Awake()
        {
            _myHealthController = GetComponent<HealthController>();
        }

        public void BroadcastHits(List<CombatHitData> hits)
        {
            if(!realtimeView.isOwnedLocallySelf) return;
            if(hits == null || hits.Count == 0) return;

            BroadcastHitsAsync(hits).Forget();
        }

        private async UniTaskVoid BroadcastHitsAsync(List<CombatHitData> hits)
        {
            if(this == null || gameObject == null) return;

            int myEntityID = _myHealthController != null ? _myHealthController.EntityID : 0;

            foreach(var hit in hits)
            {
                SendSingleHit(myEntityID, hit);

                // Lokal sistemlere (Pasif yetenekler, Yük biriktirme vs.) haber ver
                OnLocalHitCaused?.Invoke(hit);

                await UniTask.Yield(PlayerLoopTiming.Update);
            }
        }

        private void SendSingleHit(int attackerID, CombatHitData hit)
        {
            model.attackerEntityID = attackerID;
            model.targetEntityID   = hit.TargetEntityID;
            model.damageAmount     = hit.Damage;
            model.isCritical       = hit.IsCritical;
            model.damageType       = (int)hit.DamageType;

            model.attackTrigger++;
        }

        // --- RECEIVER (Tüm Clientlar Bunu Duyar) ---
        protected override void OnRealtimeModelReplaced(CombatModel previousModel, CombatModel currentModel)
        {
            if(previousModel != null)
                previousModel.attackTriggerDidChange -= OnAttackTriggerChanged;

            if(currentModel != null)
            {
                currentModel.attackTriggerDidChange += OnAttackTriggerChanged;
                _lastTriggerValue                   =  currentModel.attackTrigger;
            }
        }

        private void OnAttackTriggerChanged(CombatModel model, int value)
        {
            if(value == _lastTriggerValue) return;
            _lastTriggerValue = value;

            OnGlobalDamageEvent?.Invoke(
                model.attackerEntityID,
                model.targetEntityID,
                model.damageAmount,
                model.isCritical,
                (DamageType)model.damageType
            );
        }
    }
}
