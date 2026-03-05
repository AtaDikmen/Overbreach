using Character.StateMachine;
using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    public abstract class CharacterCombat : MonoBehaviour
    {
        protected CharacterStateMachine _stateMachine;
        protected Animator              _animator;
        protected RealtimeView          _realtimeView;

        [Header("Cooldowns")]
        [SerializeField] protected float _secondaryCooldown = 5.0f;
        [SerializeField] protected float _ultimateCooldown = 60.0f;

        protected float _lastSecondaryTime;
        protected float _lastUltimateTime;

        protected virtual void Awake()
        {
            _stateMachine = GetComponent<CharacterStateMachine>();
            _animator     = GetComponentInChildren<Animator>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        // Input System tarafından çağrılır
        public void OnMainAttack()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            ExecuteBasicAttack();
        }

        public void OnSecondaryAttack()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            if(Time.time >= _lastSecondaryTime + _secondaryCooldown)
            {
                _lastSecondaryTime = Time.time;
                ExecuteSecondaryAttack();
            }
        }

        public void OnUltimate()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            if(Time.time >= _lastUltimateTime + _ultimateCooldown)
            {
                _lastUltimateTime = Time.time;
                ExecuteUltimate();
            }
        }

        // Alt sınıflar bunları dolduracak
        protected abstract void ExecuteBasicAttack();
        protected abstract void ExecuteSecondaryAttack();
        protected abstract void ExecuteUltimate();
    }
}
