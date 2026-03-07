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
        public delegate void AttackAnnouncedHandler(int targetID, float damage, int damageType);

        public static event AttackAnnouncedHandler OnGlobalAttackAnnounced;

        private StatsController _stats;

        private void Awake()
        {
            _stats = GetComponent<StatsController>();
        }

        public void AnnounceAttack(int targetClientID, float damageOverride = -1f, int type = 0)
        {
            if(!realtimeView.isOwnedLocallySelf) return;

            // Eğer mermi/yetenek özel bir hasara sahip değilse karakterin statını kullan
            float finalDamage = (damageOverride < 0) ? _stats.Damage.Value : damageOverride;

            model.targetClientID = targetClientID;
            model.damageAmount   = finalDamage;
            model.damageType     = type;

            model.attackTrigger++;
        }

        // --- RECEIVER (Tüm Clientlar Bunu Duyar) ---
        protected override void OnRealtimeModelReplaced(CombatModel previousModel, CombatModel currentModel)
        {
            if(previousModel != null)
                previousModel.attackTriggerDidChange -= OnAttackTriggerChanged;

            if(currentModel != null)
                currentModel.attackTriggerDidChange += OnAttackTriggerChanged;
        }

        private void OnAttackTriggerChanged(CombatModel model, int value)
        {
            OnGlobalAttackAnnounced?.Invoke(model.targetClientID, model.damageAmount, model.damageType);
        }
    }
}
