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
        
        // Input Sistemi
        private InputActions _inputActions; 

        public float MoveSpeed => _core.IsInitialized ? _core.StatsController.MoveSpeed.Value : 0f;
        public float SprintSpeed => MoveSpeed * 1.5f; 

        [Header("Physics Settings")]
        [SerializeField] private float _gravity = -15.0f; // Yerçekimi biraz daha sert olsun
        [SerializeField] private float _jumpHeight = 2.0f;

        // Getterlar
        public Animator            Animator   => _core.Animator;
        public CharacterController Controller => _core.CharacterController;
        public float               Gravity    => _gravity;
        public float               JumpHeight => _jumpHeight;

        // Input Değişkenleri
        public Vector2 CurrentMovementInput { get; private set; }
        public Vector3 CurrentMovement      { get; set; }
        public bool    IsJumpPressed        { get; private set; }
        public bool    IsSprintPressed      { get; private set; }

        // Animasyon ID'leri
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

            _inputActions = new InputActions();
            AssignAnimationIDs();
        }

        public void EnableInput()
        {
            _inputActions.Player.Enable();
            _currentState.EnterState();
        }

        public void DisableInput()
        {
            _inputActions.Player.Disable();
        }

        private void Update()
        {
            if (!_core.IsInitialized) return;
            
            if (_core.RealtimeView.isOwnedLocallySelf)
            {
                HandleInput();
                _currentState.UpdateState();
            }
        }

        private void HandleInput()
        {
            CurrentMovementInput = _inputActions.Player.Move.ReadValue<Vector2>();
            IsJumpPressed        = _inputActions.Player.Jump.WasPressedThisFrame();
            IsSprintPressed      = _inputActions.Player.Sprint.IsPressed();

            if (_core.CombatSystem != null)
            {
                bool isMainAttackPressed = _inputActions.Player.Attack.IsPressed();
                _core.CombatSystem.SetMainAttackInput(isMainAttackPressed);

                bool isSecondaryPressed = _inputActions.Player.SecondaryAttack.IsPressed();
                _core.CombatSystem.OnSecondaryAttackInput(isSecondaryPressed);

                if(_inputActions.Player.Ultimate.WasPressedThisFrame())
                    _core.CombatSystem.OnUltimateInput();
            }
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
    }
}
