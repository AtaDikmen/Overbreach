using Enums;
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
            CombatBroadcaster.OnGlobalDamageEvent += HandleDamageEvent;
        }

        private void OnDisable()
        {
            CombatBroadcaster.OnGlobalDamageEvent -= HandleDamageEvent;
        }

        private void HandleDamageEvent(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_healthController.EntityID == targetID)
            {
                //Debug.Log($"<color=red>[HIT]</color> Entity {targetID} hasar aldı. Vuran: {attackerID}, Miktar: {damage}");
                _healthController.TakeDamage(damage, isCritical);
            }
        }
    }
}
