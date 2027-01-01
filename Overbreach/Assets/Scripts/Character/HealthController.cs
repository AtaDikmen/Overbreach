using Core.Managers;
using Interfaces;
using Models;
using Normal.Realtime;
using Stats;
using UnityEngine;
using UnityEngine.Events;

namespace Character
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(StatsController))]
    public class HealthController : RealtimeComponent<HealthModel>, IDamageable
    {
        private StatsController        _stats;
        private Combat.CharacterCombat _combat;
        private bool                   _isInitialized = false;

        public UnityEvent                                            OnDeath;
        public UnityEvent                                            OnRevive;
        public UnityEvent<float, float>                              OnHealthChanged;
        public UnityEvent                                            OnDamageTaken;
        public event          System.Action<float>                   DamageReceived;
        internal static event System.Action<HealthController, float> HealthLost;
        private float                                                _lastObservedHealth;

        public float CurrentHealth => model?.currentHealth ?? 0f;
        public float MaxHealth     => model?.maxHealth ?? 0f;
        public bool  IsDead        => model is { isDead: true };
        public int   EntityID      => model?.entityID ?? 0;

        private void Awake()
        {
            _stats  = GetComponent<StatsController>();
            _combat = GetComponent<Combat.CharacterCombat>();
        }

        public void Initialize() => Initialize(false);

        internal void Initialize(bool preserveHealth)
        {
            if(_stats == null || !_stats.IsInitialized)
            {
                Debug.LogError("HealthController başlatılamadı çünkü Stats hazır değil!");
                return;
            }

            SubscribeToStats();

            if(!preserveHealth && realtimeView.isOwnedLocallySelf)
            {
                // A pooled minion can respawn before its previous shield would expire.
                _shield             = _shieldUntil = 0f;
                model.maxHealth     = _stats.Health.Value;
                model.currentHealth = _stats.Health.Value;
                model.isDead        = false;
            }

            if(!realtimeView.isOwnedLocallySelf)
                OnHealthChanged?.Invoke(model.currentHealth, model.maxHealth);

            _isInitialized = true;
        }

        private void OnEnable()
        {
            if(_isInitialized)
                SubscribeToStats();
        }

        private void OnDisable()
        {
            UnsubscribeFromStats();
        }

        private void SubscribeToStats()
        {
            if(_stats != null && _stats.Health != null)
            {
                _stats.Health.OnValueChanged -= HandleMaxHealthChanged;
                _stats.Health.OnValueChanged += HandleMaxHealthChanged;
            }
        }

        private void UnsubscribeFromStats()
        {
            if(_stats?.Health != null)
                _stats.Health.OnValueChanged -= HandleMaxHealthChanged;
        }

        private void HandleMaxHealthChanged(float newMaxHealth)
        {
            if(!realtimeView.isOwnedLocallySelf) return;

            model.maxHealth = newMaxHealth;

            if(model.currentHealth > newMaxHealth)
                model.currentHealth = newMaxHealth;
        }

        private MatchStatisticManager.DamageHistory      _history;
        internal static event System.Action<int, string> PlayerEliminated;

        private void OnElimination(HealthModel source, string report)
        {
            if(TryGetComponent<CharacterCore>(out var hero) && hero.ParticipantId >= 0)
                PlayerEliminated?.Invoke(hero.ParticipantId, report);
        }

        private float _shield, _shieldUntil;
        public void Shield(float amount)
        {
            _shield      = amount;
            _shieldUntil = Time.time + 4f;
        }

        public void TakeDamage(float rawDamage, bool isCritical = false) => TakeDamage(rawDamage, isCritical, 0);

        internal void TakeDamage(float rawDamage, bool isCritical, int attackerId)
        {
            if(!realtimeView.isOwnedLocallySelf || model.isDead) return;

            float currentArmor = Mathf.Max(_stats.Armor.Value, 0f);

            // Percentage Damage Reduction
            float damageMultiplier  = 100f / (100f + currentArmor);
            float finalDamage       = rawDamage * damageMultiplier;
            if(_combat) finalDamage *= _combat.IncomingDamageMultiplier;

            if(Time.time < _shieldUntil)
            {
                float absorbed = Mathf.Min(_shield, finalDamage);
                _shield     -= absorbed;
                finalDamage -= absorbed;
            }
            float oldHealth = model.currentHealth;
            model.currentHealth = Mathf.Max(model.currentHealth - finalDamage, 0f);

            if(model.currentHealth < oldHealth)
            {
                if(TryGetComponent(out CharacterCore victim))
                {
                    _history ??= new MatchStatisticManager.DamageHistory(model.elimination);
                    var source = EntityRegistry.GetTransform(attackerId);
                    int killer = -1;
                    if(source && victim.PlayerTeam != Enums.Team.Neutral && source.TryGetComponent(out CharacterCore attacker) &&
                       attacker.PlayerTeam != Enums.Team.Neutral && attacker.PlayerTeam != victim.PlayerTeam)
                        killer = attacker.ParticipantId;
                    _history.Hit(killer, Time.time);
                    if(model.currentHealth <= 0)
                        model.elimination = _history.Finish(killer, Time.time);
                }
                DamageReceived?.Invoke(oldHealth - model.currentHealth);
                OnDamageTaken?.Invoke();
            }

            if(model.currentHealth <= 0 && !model.isDead)
            {
                model.currentHealth = 0;
                model.isDead        = true;
            }
        }

        public void Heal(float amount)
        {
            if(!realtimeView.isOwnedLocallySelf || model.isDead) return;
            model.currentHealth = Mathf.Min(model.currentHealth + amount, model.maxHealth);
        }

        public void Resurrect()
        {
            if(!realtimeView.isOwnedLocallySelf) return;

            model.isDead        = false;
            model.currentHealth = model.maxHealth;
        }

        protected override void OnRealtimeModelReplaced(HealthModel previousModel, HealthModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.eliminationDidChange   -= OnElimination;
                previousModel.currentHealthDidChange -= OnCurrentHealthChanged;
                previousModel.maxHealthDidChange     -= OnMaxHealthChanged;
                previousModel.isDeadDidChange        -= OnIsDeadChanged;

                EntityRegistry.Unregister(previousModel.entityID);
            }

            if(currentModel != null)
            {
                _history                            =  null;
                currentModel.eliminationDidChange   += OnElimination;
                _lastObservedHealth                 =  currentModel.currentHealth;
                currentModel.currentHealthDidChange += OnCurrentHealthChanged;
                currentModel.maxHealthDidChange     += OnMaxHealthChanged;
                currentModel.isDeadDidChange        += OnIsDeadChanged;

                if(realtimeView.isOwnedLocallySelf)
                {
                    if(currentModel.entityID == 0)
                        currentModel.entityID = Random.Range(100000, 99999999);
                }
                EntityRegistry.Register(currentModel.entityID, transform);

                OnHealthChanged?.Invoke(currentModel.currentHealth, currentModel.maxHealth);
                if(currentModel.isDead) OnDeath?.Invoke();
            }
        }

        private void OnCurrentHealthChanged(HealthModel model, float value)
        {
            // DamageReceived only runs on the victim's owner. Observe replicated HP for nearby allies.
            float lost = Mathf.Min(_lastObservedHealth, model.maxHealth) - value;
            _lastObservedHealth = value;
            if(lost > 0) HealthLost?.Invoke(this, lost);
            OnHealthChanged?.Invoke(value, model.maxHealth);
        }

        private void OnMaxHealthChanged(HealthModel model, float value)
        {
            OnHealthChanged?.Invoke(model.currentHealth, value);
        }

        private void OnIsDeadChanged(HealthModel model, bool isDead)
        {
            if(isDead)
            {
                OnDeath?.Invoke();
                EntityRegistry.NotifyDeath(model.entityID);
            }
            else
            {
                EntityRegistry.NotifyRevive(model.entityID);
                OnRevive?.Invoke();
            }
        }

        private void OnDestroy()
        {
            if(model != null)
                EntityRegistry.Unregister(model.entityID);
        }
    }
}
