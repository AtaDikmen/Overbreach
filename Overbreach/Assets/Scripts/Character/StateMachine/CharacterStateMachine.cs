using UnityEngine;

namespace Character.StateMachine
{

    [RequireComponent(typeof(CharacterController))]
    public class CharacterStateMachine : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private Animator _animator;
        private CharacterController _characterController;

        [Header("Movement Speeds")]
        [SerializeField] private float _walkSpeed = 2.0f;
        [SerializeField] private float _runSpeed      = 5.0f;
        [SerializeField] private float _sprintSpeed   = 8.0f;
        [SerializeField] private float _rotationSpeed = 10.0f;
        [SerializeField] private float _gravity       = -9.81f;
        
        private InputActions _inputActions;
        
        public Vector2 CurrentMovementInput { get; private set; }
        public Vector3 CurrentMovement      { get; set; }

        // State Sistemi Değişkenleri
        private CharacterState        _currentState;
        private CharacterStateFactory _states;
        private float                 _speedModifier = 1.0f;

        // Input Değişkenleri (Global erişim için)
        public bool IsJumpPressed   { get; private set; }
        public bool IsSprintPressed { get; private set; }
        public bool IsAttackPressed { get; private set; }

        // Getterlar (State'lerin erişmesi için)
        public Animator            Animator      => _animator;
        public CharacterController Controller    => _characterController;
        public float               WalkSpeed     => _walkSpeed;
        public float               RunSpeed      => _runSpeed;
        public float               SprintSpeed   => _sprintSpeed;
        public float               RotationSpeed => _rotationSpeed;
        public float               Gravity       => _gravity;

        public int AnimIDInputX           { get; private set; }
        public int AnimIDInputZ           { get; private set; }
        public int AnimIDVerticalVelocity { get; private set; }
        public int AnimIDIsGrounded       { get; private set; }
        public int AnimIDJump             { get; private set; }

        private void Awake()
        {
            AssignAnimationIDs();

            _characterController = GetComponent<CharacterController>();

            _states       = new CharacterStateFactory(this);
            _currentState = _states.Idle();
            _currentState.EnterState();
            
            _inputActions = new InputActions();
        }
        
        private void OnEnable()
        {
            _inputActions.Player.Enable();
        }

        private void OnDisable()
        {
            _inputActions.Player.Disable();
        }

        private void Update()
        {
            HandleInput();
            _currentState.UpdateState();
            ApplyGravity();
        }

        private void HandleInput()
        {
            CurrentMovementInput = _inputActions.Player.Move.ReadValue<Vector2>();
        
            IsJumpPressed   = _inputActions.Player.Jump.WasPressedThisFrame();
            IsSprintPressed = _inputActions.Player.Sprint.IsPressed(); // Sprint basılı tutularak yapılır
            IsAttackPressed = _inputActions.Player.Attack.WasPressedThisFrame();
        }

        private void ApplyGravity()
        {
            if(_characterController.isGrounded)
            {
                CurrentMovement = new Vector3(CurrentMovement.x, -0.5f, CurrentMovement.z);
            }
            else
            {
                CurrentMovement = new Vector3(CurrentMovement.x, CurrentMovement.y + _gravity * Time.deltaTime, CurrentMovement.z);
            }
        }

        // State Değiştirme Metodu
        public void SwitchState(CharacterState newState)
        {
            _currentState.ExitState();
            _currentState = newState;
            _currentState.EnterState();
        }

        public void SetSpeedModifier(float modifier)
        {
            _speedModifier = modifier;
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
