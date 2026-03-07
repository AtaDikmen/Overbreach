using Interfaces;
using NetworkModels;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.Events;

namespace Character
{
    [RequireComponent(typeof(RealtimeView))]
    public class HealthController : RealtimeComponent<HealthModel>, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private float initialMaxHealth = 100f;
        [SerializeField] private float armor = 5f;

        public UnityEvent<float, float> OnHealthChanged;
        public UnityEvent               OnDeath;

        private void Start()
        {
            if(realtimeView.isOwnedLocallySelf)
            {
                model.maxHealth     = initialMaxHealth;
                model.currentHealth = initialMaxHealth;
            }
        }

        public void TakeDamage(float rawDamage, bool isCritical = false)
        {
            // Kural: Sadece sahibi kendi canını düşürebilir.
            if(!realtimeView.isOwnedLocallySelf) return;
            if(model.isDead) return;

            float finalDamage = Mathf.Max(rawDamage - armor, 0);
            model.currentHealth = Mathf.Max(model.currentHealth - finalDamage, 0f);

            if(model.currentHealth <= 0)
            {
                model.currentHealth = 0;
                if(!model.isDead)
                {
                    model.isDead = true;
                    // Ölüm işlemleri...
                }
            }
        }

        public void Heal(float amount)
        {
            if(!realtimeView.isOwnedLocallySelf) return;
            if(model.isDead) return;
            model.currentHealth = Mathf.Min(model.currentHealth + amount, model.maxHealth);
        }

        // UI Güncelleme kısmı (Model Callbackleri)
        protected override void OnRealtimeModelReplaced(HealthModel previousModel, HealthModel currentModel)
        {
            if(currentModel != null)
            {
                currentModel.currentHealthDidChange += (m, val) => OnHealthChanged?.Invoke(val, m.maxHealth);
                currentModel.isDeadDidChange += (m, dead) =>
                {
                    if(dead) OnDeath?.Invoke();
                };
            }
        }

        public float CurrentHealth => model.currentHealth;
        public float MaxHealth     => model.maxHealth;
        public bool  IsDead        => model.isDead;
    }
}
