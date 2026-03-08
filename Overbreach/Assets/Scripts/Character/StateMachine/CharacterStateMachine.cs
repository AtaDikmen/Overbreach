using Normal.Realtime;
using UnityEngine;

namespace Character.StateMachine
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    public class CharacterStateMachine : MonoBehaviour
    {
        private CharacterCore         _core;
        private CharacterStateFactory _states;
        private CharacterState        _currentState;

        public CharacterCore       Core       => _core;
        public Animator            Animator   => _core.Animator;
        public CharacterController Controller => _core.CharacterController;

        public float MoveSpeed   => (_core != null && _core.IsInitialized) ? _core.StatsController.MoveSpeed.Value : 5f;
        public float SprintSpeed => MoveSpeed * 1.5f;

        private const float JumpBufferTime = 0.1f;
        private       float _jumpBufferCounter;

        [Header("Physics Settings")]
        [SerializeField] private float _gravity = -20.0f; // Biraz daha tok bir düşüş
        [SerializeField] private float _jumpHeight = 2.0f;

        public float Gravity    => _gravity;
        public float JumpHeight => _jumpHeight;

        public Vector2 CurrentMovementInput { get; private set; }
        public Vector3 CurrentMovement      { get; set; }
        public bool    IsSprintPressed      { get; private set; }

        public int AnimIDInputX           { get; private set; }
        public int AnimIDInputZ           { get; private set; }
        public int AnimIDVerticalVelocity { get; private set; }
        public int AnimIDIsGrounded       { get; private set; }
        public int AnimIDJump             { get; private set; }

        private void Awake()
        {
            _core         = GetComponent<CharacterCore>();
            _states       = new CharacterStateFactory(this);
            _currentState = _states.Grounded();

            AssignAnimationIDs();
        }

        public void EnableInput()
        {
            if(_core.InputService != null)
            {
                _core.InputService.OnMovement        += OnMoveInput;
                _core.InputService.OnSprint          += OnSprintInput;
                _core.InputService.OnJump            += OnJumpInput;
                _core.InputService.OnMainAttack      += OnMainAttackInput;
                _core.InputService.OnSecondaryAttack += OnSecondaryAttackInput;
                _core.InputService.OnUltimate        += OnUltimateInput;
            }

            _currentState.EnterState();
        }

        public void DisableInput()
        {
            if(_core.InputService == null)
                return;

            _core.InputService.OnMovement        -= OnMoveInput;
            _core.InputService.OnSprint          -= OnSprintInput;
            _core.InputService.OnJump            -= OnJumpInput;
            _core.InputService.OnMainAttack      -= OnMainAttackInput;
            _core.InputService.OnSecondaryAttack -= OnSecondaryAttackInput;
            _core.InputService.OnUltimate        -= OnUltimateInput;
        }

        private void Update()
        {
            if(!_core.IsInitialized || !_core.RealtimeView.isOwnedLocallySelf) return;

            if(_jumpBufferCounter > 0)
                _jumpBufferCounter -= Time.deltaTime;

            _currentState.UpdateState();
        }

        #region Input Event Handlers
        private void OnMoveInput(Vector2 input)     => CurrentMovementInput = input;
        private void OnSprintInput(bool  isPressed) => IsSprintPressed = isPressed;
        private void OnJumpInput()                  => _jumpBufferCounter = JumpBufferTime;

        private void OnMainAttackInput(bool      isPressed) => _core.CombatSystem?.SetMainAttackInput(isPressed);
        private void OnSecondaryAttackInput(bool isPressed) => _core.CombatSystem?.OnSecondaryAttackInput(isPressed);
        private void OnUltimateInput()                      => _core.CombatSystem?.OnUltimateInput();
        #endregion

        public bool ConsumeJumpInput()
        {
            if(_jumpBufferCounter > 0)
            {
                _jumpBufferCounter = 0;
                return true;
            }
            return false;
        }

        public void SwitchState(CharacterState newState)
        {
            _currentState.ExitState();
            _currentState = newState;
            _currentState.EnterState();
        }

        private void AssignAnimationIDs()
        {
            AnimIDInputX           = Animator.StringToHash("InputX");
            AnimIDInputZ           = Animator.StringToHash("InputZ");
            AnimIDVerticalVelocity = Animator.StringToHash("VerticalVelocity");
            AnimIDIsGrounded       = Animator.StringToHash("IsGrounded");
            AnimIDJump             = Animator.StringToHash("Jump");
        }
        
        public void TriggerDeath()
        {
            SwitchState(_states.Dead());
        }

        public void TriggerRespawn()
        {
            SwitchState(_states.Grounded());
        }
    }
}
