using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    public abstract class CharacterCombat : MonoBehaviour
    {
        protected CharacterCore     Core;
        protected CombatBroadcaster Broadcaster;

        protected float CurrentAttackSpeed;

        [Header("Combat Settings")]
        [SerializeField] protected float _secondaryCooldown = 5.0f;
        [SerializeField] protected float _ultimateCooldown    = 60.0f;

        protected float CalculatedMainCooldown;
        protected float LastMainAttackTime;
        protected float LastSecondaryTime;
        protected float LastUltimateTime;

        protected int AnimIDAttackSpeedMult;

        private bool _isMainAttackPressed;

        protected virtual void Awake()
        {
            Core        = GetComponent<CharacterCore>();
            Broadcaster = GetComponent<CombatBroadcaster>();

            AnimIDAttackSpeedMult = Animator.StringToHash("AttackSpeedMult");
        }

        protected virtual void Start()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
                InitializeCombatStats();
        }

        private void OnEnable()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
            {
                Core.StatsController.AttackSpeed.OnValueChanged += UpdateAttackSpeed;
                UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
            }
        }

        private void OnDisable()
        {
            if(Core.StatsController != null && Core.StatsController.IsInitialized)
                Core.StatsController.AttackSpeed.OnValueChanged -= UpdateAttackSpeed;
        }

        public void InitializeCombatStats()
        {
            UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value);
        }

        private void UpdateAttackSpeed(float newSpeed)
        {
            CurrentAttackSpeed = newSpeed;

            if(CurrentAttackSpeed > 0)
                CalculatedMainCooldown = (1.0f / CurrentAttackSpeed) * 0.85f; 
            else
                CalculatedMainCooldown = 1.0f;

            Core.Animator.SetFloat(AnimIDAttackSpeedMult, CurrentAttackSpeed);
        }

        protected virtual void Update()
        {
            if(!Core.IsInitialized) return;

            if(CurrentAttackSpeed <= 0 && Core.StatsController.IsInitialized)
                InitializeCombatStats();
            
            if(Input.GetKeyDown(KeyCode.K))
                UpdateAttackSpeed(Core.StatsController.AttackSpeed.Value * 5f);

            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            HandleMainAttackLogic();
        }

        public void SetMainAttackInput(bool isPressed)
        {
            _isMainAttackPressed = isPressed;
        }

        private void HandleMainAttackLogic()
        {
            if(_isMainAttackPressed && Time.time >= LastMainAttackTime + CalculatedMainCooldown)
            {
                LastMainAttackTime = Time.time;
                StartAttackAnimation();
            }
        }

        public void OnSecondaryAttackInput(bool isPressed)
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            if(isPressed && Time.time >= LastSecondaryTime + _secondaryCooldown)
            {
                LastSecondaryTime = Time.time;
                StartSecondaryAnimation();
            }
        }

        public void OnUltimateInput()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;

            if(Time.time >= LastUltimateTime + _ultimateCooldown)
            {
                LastUltimateTime = Time.time;
                StartUltimateAnimation();
            }
        }

        protected abstract void StartAttackAnimation();
        protected abstract void StartSecondaryAnimation();
        protected abstract void StartUltimateAnimation();

        public void PerformAttackLogic(int side = 0)
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            SpawnBasicAttack(side);
        }

        public void PerformSecondaryLogic()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            SpawnSecondaryAttack();
        }

        public void PerformUltimateLogic()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf) return;
            SpawnUltimate();
        }

        protected abstract void SpawnBasicAttack(int side);
        protected abstract void SpawnSecondaryAttack();
        protected abstract void SpawnUltimate();
    }
}
