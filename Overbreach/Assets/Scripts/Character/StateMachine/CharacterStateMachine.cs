using Character.Combat;
using Normal.Realtime;
using UnityEngine;

namespace Character.StateMachine
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    public class CharacterStateMachine : MonoBehaviour
    {
        [Header("Network & Components")]
        [SerializeField] private Animator _animator;
        [SerializeField] private GameObject _cameraRoot;

        private CharacterController _characterController;
        private RealtimeView        _realtimeView;
        private RealtimeTransform   _realtimeTransform;
        private CharacterCombat     _combatSystem;
        private HealthController    _healthController;

        private bool _isInitialized = false;

        [Header("Movement Speeds")]
        [SerializeField] private float _walkSpeed = 2.0f;
        [SerializeField] private float _runSpeed      = 5.0f;
        [SerializeField] private float _sprintSpeed   = 8.0f;
        [SerializeField] private float _rotationSpeed = 50.0f;

        [Header("Physics Settings")]
        [SerializeField] private float _gravity = -9.81f;
        [SerializeField] private float _jumpHeight = 2.5f;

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

        // Getterlar (State'lerin erişmesi için)
        public Animator            Animator   => _animator;
        public CharacterController Controller => _characterController;

        public float WalkSpeed   => _walkSpeed * _speedModifier;
        public float RunSpeed    => _runSpeed * _speedModifier;
        public float SprintSpeed => _sprintSpeed * _speedModifier;

        public float RotationSpeed => _rotationSpeed;
        public float Gravity       => _gravity;
        public float JumpHeight    => _jumpHeight;
        public float SpeedModifier => _speedModifier;

        public int AnimIDInputX           { get; private set; }
        public int AnimIDInputZ           { get; private set; }
        public int AnimIDVerticalVelocity { get; private set; }
        public int AnimIDIsGrounded       { get; private set; }
        public int AnimIDJump             { get; private set; }

        public Transform MainCameraTransform { get; private set; }

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _realtimeView        = GetComponent<RealtimeView>();
            _realtimeTransform   = GetComponent<RealtimeTransform>();
            _combatSystem        = GetComponent<CharacterCombat>();
            _healthController    = GetComponent<HealthController>();

            AssignAnimationIDs();

            _states       = new CharacterStateFactory(this);
            _currentState = _states.Grounded();

            _inputActions = new InputActions();
        }

        private void Start()
        {
            InitializeCharacter();
        }

        private void InitializeCharacter()
        {
            if(_isInitialized) return;

            if(_realtimeView.isOwnedLocallySelf)
            {
                Debug.Log("Local Player Initialized");

                _inputActions.Player.Enable();
                if(_cameraRoot != null) _cameraRoot.SetActive(true);
                if(Camera.main != null) MainCameraTransform = Camera.main.transform;

                _realtimeTransform.RequestOwnership();

                PlayerHUD.Instance.RegisterPlayer(_healthController);
            }
            else
            {
                Debug.Log("Remote Player Initialized");

                _inputActions.Player.Disable();
                if(_cameraRoot != null) _cameraRoot.SetActive(false);
            }

            _currentState.EnterState();
            _isInitialized = true;
        }

        private void OnDisable()
        {
            if(_realtimeView.isOwnedLocallySelf)
                _inputActions.Player.Disable();
        }

        private void Update()
        {
            if(!_isInitialized)
            {
                InitializeCharacter();
                return;
            }

            if(_realtimeView.isOwnedLocallySelf)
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

            if(_combatSystem != null)
            {
                bool isMainAttackPressed = _inputActions.Player.Attack.IsPressed();
                _combatSystem.SetMainAttackInput(isMainAttackPressed);

                bool isSecondaryPressed = _inputActions.Player.SecondaryAttack.IsPressed();
                _combatSystem.OnSecondaryAttackInput(isSecondaryPressed);

                if(_inputActions.Player.Ultimate.WasPressedThisFrame())
                    _combatSystem.OnUltimateInput();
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
