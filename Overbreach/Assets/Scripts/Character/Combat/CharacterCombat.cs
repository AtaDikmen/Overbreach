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
        
        [Header("Stats")]
        [SerializeField] protected float _baseAttackSpeed = 1.0f;

        [Header("General Combat Stats")]
        [SerializeField] protected float _mainAttackCooldown = 0.5f;
        [SerializeField] protected float _secondaryCooldown = 5.0f;
        [SerializeField] protected float _ultimateCooldown  = 60.0f;

        [Header("Control Settings")]
        [SerializeField] protected bool _isAutoAttackEnabled = false;

        protected float _lastMainAttackTime;
        protected float _lastSecondaryTime;
        protected float _lastUltimateTime;
        protected float _currentAttackSpeed;
        protected int   _animIDAttackSpeedMult;

        private bool _isMainAttackPressed;
        private bool _wasMainAttackPressedLastFrame;

        protected virtual void Awake()
        {
            _stateMachine = GetComponent<CharacterStateMachine>();
            _animator     = GetComponentInChildren<Animator>();
            _realtimeView = GetComponent<RealtimeView>();
            
            _animIDAttackSpeedMult = Animator.StringToHash("AttackSpeedMult");
            
            // Başlangıç hızı
            _currentAttackSpeed = _baseAttackSpeed;
            
            // Cooldown süresini hıza göre ayarla (1 saniye / Saldırı Hızı)
            _mainAttackCooldown = 1.0f / _currentAttackSpeed;
        }

        protected virtual void Update()
        {
            // Animator'a hızı sürekli bildir (Dinamik bufflar vs. için)
            // Eğer Normcore RealtimeAnimator kullanıyorsan, bu parametre otomatik senkronize olur.
            _animator.SetFloat(_animIDAttackSpeedMult, _currentAttackSpeed);
            
            if(!_realtimeView.isOwnedLocallySelf) return;

            HandleMainAttackLogic();
        }

        public void SetMainAttackInput(bool isPressed)
        {
            _isMainAttackPressed = isPressed;
        }

        private void HandleMainAttackLogic()
        {
            // Cooldown kontrolü
            if(Time.time < _lastMainAttackTime + _mainAttackCooldown) return;

            bool shouldAttack = false;

            if(_isAutoAttackEnabled)
            {
                if(_isMainAttackPressed) shouldAttack = true;
            }
            else
            {
                if(_isMainAttackPressed && !_wasMainAttackPressedLastFrame) shouldAttack = true;
            }

            if(shouldAttack)
            {
                _lastMainAttackTime = Time.time;
                StartAttackAnimation(); // Sadece animasyonu başlatır
            }

            _wasMainAttackPressedLastFrame = _isMainAttackPressed;
        }

        public void OnSecondaryAttackInput(bool isPressed)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(isPressed && Time.time >= _lastSecondaryTime + _secondaryCooldown)
            {
                _lastSecondaryTime = Time.time;
                StartSecondaryAnimation();
            }
        }

        public void OnUltimateInput()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(Time.time >= _lastUltimateTime + _ultimateCooldown)
            {
                _lastUltimateTime = Time.time;
                StartUltimateAnimation();
            }
        }

        // ----------------------------------------------------------------------
        // AŞAMA 1: ANİMASYONU BAŞLATMA (Input Geldiğinde)
        // ----------------------------------------------------------------------
        protected abstract void StartAttackAnimation();
        protected abstract void StartSecondaryAnimation();
        protected abstract void StartUltimateAnimation();

        // ----------------------------------------------------------------------
        // AŞAMA 2: EYLEMİ GERÇEKLEŞTİRME (Animation Event Geldiğinde)
        // ----------------------------------------------------------------------
        
        // Bu metot CharacterAnimationEvents tarafından çağrılır.
        public void PerformAttackLogic()
        {
            // ÖNEMLİ: Animasyon Event'i her client'ta çalışır (Animator senkronize olduğu için).
            // Ancak biz mermiyi sadece Sahibi (Owner) spawn etsin istiyoruz.
            // Normcore zaten spawn edilen objeyi diğerlerine dağıtacaktır.
            if (!_realtimeView.isOwnedLocallySelf) return;

            SpawnBasicAttack();
        }

        public void PerformSecondaryLogic()
        {
            if (!_realtimeView.isOwnedLocallySelf) return;
            SpawnSecondaryAttack();
        }

        public void PerformUltimateLogic()
        {
            if (!_realtimeView.isOwnedLocallySelf) return;
            SpawnUltimate();
        }

        protected abstract void SpawnBasicAttack();
        protected abstract void SpawnSecondaryAttack();
        protected abstract void SpawnUltimate();
        
        public void ModifyAttackSpeed(float multiplier)
        {
            _currentAttackSpeed = _baseAttackSpeed * multiplier;
            _mainAttackCooldown = 1.0f / _currentAttackSpeed; 
        }
    }
}