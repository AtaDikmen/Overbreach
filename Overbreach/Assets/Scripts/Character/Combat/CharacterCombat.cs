using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    public abstract class CharacterCombat : MonoBehaviour
    {
        protected CharacterCore     _core;
        protected CombatBroadcaster _broadcaster;

        // Stat'tan gelen güncel değer
        protected float _currentAttackSpeed;

        [Header("Combat Settings")]
        [SerializeField] protected float _secondaryCooldown = 5.0f;
        [SerializeField] protected float _ultimateCooldown    = 60.0f;
        [SerializeField] protected bool  _isAutoAttackEnabled = false;

        // Dinamik Cooldown (Hıza göre değişir)
        protected float _calculatedMainCooldown;

        protected float _lastMainAttackTime;
        protected float _lastSecondaryTime;
        protected float _lastUltimateTime;

        protected int _animIDAttackSpeedMult;

        // Input Durumları
        private bool _isMainAttackPressed;
        private bool _wasMainAttackPressedLastFrame;

        protected virtual void Awake()
        {
            _core        = GetComponent<CharacterCore>();
            _broadcaster = GetComponent<CombatBroadcaster>();

            _animIDAttackSpeedMult = Animator.StringToHash("AttackSpeedMult");
        }

        protected virtual void Start()
        {
            if(_core.StatsController != null && _core.StatsController.IsInitialized)
            {
                InitializeCombatStats();
            }
        }

        private void OnEnable()
        {
            if(_core.StatsController != null && _core.StatsController.IsInitialized)
            {
                _core.StatsController.AttackSpeed.OnValueChanged += UpdateAttackSpeed;
                UpdateAttackSpeed(_core.StatsController.AttackSpeed.Value);
            }
        }

        private void OnDisable()
        {
            if(_core.StatsController != null && _core.StatsController.IsInitialized)
                _core.StatsController.AttackSpeed.OnValueChanged -= UpdateAttackSpeed;
        }

        public void InitializeCombatStats()
        {
            UpdateAttackSpeed(_core.StatsController.AttackSpeed.Value);
        }

        private void UpdateAttackSpeed(float newSpeed)
        {
            _currentAttackSpeed = newSpeed;

            if(_currentAttackSpeed > 0)
                _calculatedMainCooldown = 1.0f / _currentAttackSpeed;
            else
                _calculatedMainCooldown = 1.0f; // Güvenlik

            // Animator'a hızı bildir (Animasyonun oynatma hızını değiştirmek için)
            _core.Animator.SetFloat(_animIDAttackSpeedMult, _currentAttackSpeed);
        }

        protected virtual void Update()
        {
            // Statlar henüz yüklenmediyse işlem yapma
            if(!_core.IsInitialized) return;

            // Eğer statlara abone olmadıysak (Start'ta Core hazır değilse)
            // burada bir kez kontrol edip abone olabiliriz (Lazy Init)
            if(_currentAttackSpeed <= 0 && _core.StatsController.IsInitialized)
            {
                InitializeCombatStats();
                // Event'i Update içinde bağlamıyoruz, OnEnable hallediyor veya manuel çağırıyoruz.
            }

            if(!_core.RealtimeView.isOwnedLocallySelf) return;

            HandleMainAttackLogic();
        }

        public void SetMainAttackInput(bool isPressed)
        {
            _isMainAttackPressed = isPressed;
        }

        private void HandleMainAttackLogic()
        {
            // Cooldown kontrolü
            if(Time.time < _lastMainAttackTime + _calculatedMainCooldown) return;

            bool shouldAttack = false;

            if(_isAutoAttackEnabled)
            {
                if(_isMainAttackPressed)
                    shouldAttack = true;
            }
            else
            {
                if(_isMainAttackPressed && !_wasMainAttackPressedLastFrame)
                    shouldAttack = true;
            }

            if(shouldAttack)
            {
                _lastMainAttackTime = Time.time;
                StartAttackAnimation();
            }

            _wasMainAttackPressedLastFrame = _isMainAttackPressed;
        }

        public void OnSecondaryAttackInput(bool isPressed)
        {
            if(!_core.RealtimeView.isOwnedLocallySelf) return;

            if(isPressed && Time.time >= _lastSecondaryTime + _secondaryCooldown)
            {
                _lastSecondaryTime = Time.time;
                StartSecondaryAnimation();
            }
        }

        public void OnUltimateInput()
        {
            if(!_core.RealtimeView.isOwnedLocallySelf) return;

            if(Time.time >= _lastUltimateTime + _ultimateCooldown)
            {
                _lastUltimateTime = Time.time;
                StartUltimateAnimation();
            }
        }

        protected abstract void StartAttackAnimation();
        protected abstract void StartSecondaryAnimation();
        protected abstract void StartUltimateAnimation();

        public void PerformAttackLogic(int side = 0)
        {
            if(!_core.RealtimeView.isOwnedLocallySelf) return;
            SpawnBasicAttack(side);
        }

        public void PerformSecondaryLogic()
        {
            if(!_core.RealtimeView.isOwnedLocallySelf) return;
            SpawnSecondaryAttack();
        }

        public void PerformUltimateLogic()
        {
            if(!_core.RealtimeView.isOwnedLocallySelf) return;
            SpawnUltimate();
        }

        protected abstract void SpawnBasicAttack(int side);
        protected abstract void SpawnSecondaryAttack();
        protected abstract void SpawnUltimate();
    }
}
