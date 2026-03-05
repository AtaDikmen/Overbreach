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

        [Header("General Combat Stats")]
        [SerializeField] protected float _mainAttackCooldown = 0.5f;
        [SerializeField] protected float _secondaryCooldown = 5.0f;
        [SerializeField] protected float _ultimateCooldown  = 60.0f;

        [Header("Control Settings")]
        [SerializeField] protected bool _isAutoAttackEnabled = false;

        protected float _lastMainAttackTime;
        protected float _lastSecondaryTime;
        protected float _lastUltimateTime;

        private bool _isMainAttackPressed;
        private bool _wasMainAttackPressedLastFrame;

        protected virtual void Awake()
        {
            _stateMachine = GetComponent<CharacterStateMachine>();
            _animator     = GetComponentInChildren<Animator>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        protected virtual void Update()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            HandleMainAttackLogic();
        }

        public void SetMainAttackInput(bool isPressed)
        {
            _isMainAttackPressed = isPressed;
        }

        private void HandleMainAttackLogic()
        {
            if(Time.time < _lastMainAttackTime + _mainAttackCooldown) return;

            bool shouldAttack = false;

            if(_isAutoAttackEnabled)
            {
                // Okçu/Büyücü: Basılı tutuyorsa saldır
                if(_isMainAttackPressed) shouldAttack = true;
            }
            else
            {
                // Savaşçı: Basılı tutmak yetmez, yeni tıklama lazım (Input.GetKeyDown mantığı)
                if(_isMainAttackPressed && !_wasMainAttackPressedLastFrame) shouldAttack = true;
            }

            if(shouldAttack)
            {
                _lastMainAttackTime = Time.time;
                ExecuteBasicAttack();
            }

            // Bir sonraki frame için kaydet
            _wasMainAttackPressedLastFrame = _isMainAttackPressed;
        }

        public void OnSecondaryAttackInput(bool isPressed)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(isPressed && Time.time >= _lastSecondaryTime + _secondaryCooldown)
            {
                _lastSecondaryTime = Time.time;
                ExecuteSecondaryAttack();
            }
        }

        public void OnUltimateInput()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(Time.time >= _lastUltimateTime + _ultimateCooldown)
            {
                _lastUltimateTime = Time.time;
                ExecuteUltimate();
            }
        }

        protected abstract void ExecuteBasicAttack();
        protected abstract void ExecuteSecondaryAttack();
        protected abstract void ExecuteUltimate();
    }
}
