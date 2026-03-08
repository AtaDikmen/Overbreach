using System.Collections.Generic;
using Classes;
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
        public delegate void AttackPacketHandler(int attackerID, List<CombatHitData> hits);

        public static event AttackPacketHandler OnGlobalAttackReceived;

        private int _lastTriggerValue = 0;

        public void BroadcastHits(List<CombatHitData> hits)
        {
            if(!realtimeView.isOwnedLocallySelf) return;
            if(hits == null || hits.Count == 0) return;

            AttackPacket packet = new AttackPacket
                                  {
                                      AttackerID = realtimeView.ownerIDSelf,
                                      Hits       = hits
                                  };

            string json = JsonUtility.ToJson(packet);

            model.encodedHitData = json;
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
                if(currentModel.attackTrigger != _lastTriggerValue)
                {
                    ProcessIncomingAttack(currentModel.encodedHitData);
                    _lastTriggerValue = currentModel.attackTrigger;
                }
            }
        }

        private void OnAttackTriggerChanged(CombatModel model, int value)
        {
            _lastTriggerValue = value;
            ProcessIncomingAttack(model.encodedHitData);
        }

        private void ProcessIncomingAttack(string json)
        {
            if(string.IsNullOrEmpty(json)) return;

            try
            {
                AttackPacket packet = JsonUtility.FromJson<AttackPacket>(json);
                if(packet != null && packet.Hits != null)
                {
                    OnGlobalAttackReceived?.Invoke(packet.AttackerID, packet.Hits);
                }
            }
            catch(System.Exception e)
            {
                Debug.LogError($"[CombatBroadcaster] JSON Parse Hatası: {e.Message}");
            }
        }
    }
}
