using System.Collections.Generic;
using Classes;
using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(HealthController))]
    public class CombatListener : MonoBehaviour
    {
        private RealtimeView     _realtimeView;
        private HealthController _healthController;

        private void Awake()
        {
            _realtimeView     = GetComponent<RealtimeView>();
            _healthController = GetComponent<HealthController>();
        }

        private void OnEnable()
        {
            CombatBroadcaster.OnGlobalAttackReceived += HandleAttackPacket;
        }

        private void OnDisable()
        {
            CombatBroadcaster.OnGlobalAttackReceived -= HandleAttackPacket;
        }

        private void HandleAttackPacket(int attackerID, List<CombatHitData> hits)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            if(_healthController == null || _healthController.EntityID == 0) return;

            int myEntityID = _healthController.EntityID;

            foreach(var hit in hits)
            {
                if(hit.TargetEntityID == myEntityID)
                {
                    Debug.Log($"<color=red>HASAR ALDIM!</color> ID: {myEntityID}, Hasar: {hit.Damage}");
                    _healthController.TakeDamage(hit.Damage, hit.IsCritical);
                }
            }
        }
    }
}
