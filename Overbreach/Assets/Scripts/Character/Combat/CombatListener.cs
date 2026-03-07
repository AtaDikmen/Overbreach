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
            // Tüm dünyadaki saldırı duyurularına abone ol
            CombatBroadcaster.OnGlobalAttackAnnounced += HandleGlobalAttack;
        }

        private void OnDisable()
        {
            CombatBroadcaster.OnGlobalAttackAnnounced -= HandleGlobalAttack;
        }

        private void HandleGlobalAttack(int targetID, float damage, int damageType)
        {
            // Sadece bu karakterin sahibi (Owner) hasarı işler.
            if (!_realtimeView.isOwnedLocallySelf) return;

            // Hedef ben miyim? (ClientID kontrolü)
            if (targetID == _realtimeView.ownerIDSelf)
            {
                Debug.Log($"<color=red>SALDIRI ALDIM!</color> Hasar: {damage}");
            
                // HealthController'ın "TakeDamage" fonksiyonunu çalıştır
                // Artık TakeDamage sadece yerel (Local) çalışıyor, RPC yok.
                _healthController.TakeDamage(damage); 
            }
        }
    }
}
