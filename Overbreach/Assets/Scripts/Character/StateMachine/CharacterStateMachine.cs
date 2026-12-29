using UnityEngine;

namespace Character.StateMachine
{
    public class CharacterStateMachine : MonoBehaviour
    {
        private CharacterCore         _core;
        private CharacterStateFactory _states;
        private CharacterState        _currentState;

        public CharacterCore       Core       => _core;
        public Animator            Animator   => _core.Animator;
        public CharacterController Controller => _core.CharacterController;

        public float MoveSpeed => (_core != null && _core.IsInitialized) ? _core.StatsController.MoveSpeed.Value : 5f;

        private const float JumpBufferTime = 0.1f;
        private       float _jumpBufferCounter;

        [Header("Camera")]
        [SerializeField] private Transform cameraPivot;
        [Tooltip("Fare hareketinin piksel başına yatay ve dikey dönüşü (derece).")]
        [SerializeField] private Vector2 lookSensitivity = new Vector2(0.12f, 0.085f);
        [SerializeField] private                Vector2 pitchLimits  = new Vector2(-18f, 38f);
        [SerializeField] private                float   initialPitch = 8f;
        private                                 float   _pitch;
        [SerializeField, Range(0f, 1f)] private float   impactStrength = 1f;
        private                                 float   _roll;

        public void PulseCamera(float degrees)
        {
            if(!_core.IsBot) _roll = Mathf.Max(_roll, degrees * impactStrength);
        }

        [Header("Physics Settings")]
        [SerializeField] private float _gravity = -15.0f;
        [SerializeField] private float _jumpHeight = 3.0f;

        [Header("Animation Settings")]
        [Tooltip("Animasyon paketindeki koşu animasyonunun ayak kaymadan çalıştığı ideal hız")]
        [SerializeField] private float referenceRunSpeed = 8f;
        public float ReferenceRunSpeed => referenceRunSpeed;

        public float Gravity    => _gravity;
        public float JumpHeight => _jumpHeight;

        public Vector2 CurrentMovementInput { get; private set; }
        public Vector3 CurrentMovement      { get; set; }

        public int AnimIDAnimX            { get; private set; }
        public int AnimIDAnimZ            { get; private set; }
        public int AnimIDVerticalVelocity { get; private set; }
        public int AnimIDIsGrounded       { get; private set; }
        public int AnimIDJump             { get; private set; }
        public int AnimIDSpeedMultiplier  { get; private set; }
        public int AnimIDIsMoving         { get; private set; }

        public Vector2 EffectiveInput
        {
            get
            {
                if(_core.CombatSystem != null && _core.CombatSystem.IsCasting)
                    return Vector2.zero;

                return CurrentMovementInput;
            }
        }

        private void Awake()
        {
            _core         = GetComponent<CharacterCore>();
            _states       = new CharacterStateFactory(this);
            _currentState = _states.Grounded();

            AssignAnimationIDs();
        }

        public bool InputEnabled { get; private set; }

        internal bool CanRecall => (InputEnabled || _core.IsBot) && _currentState == _states.Grounded() &&
                                   Controller.enabled && Controller.isGrounded &&
                                   _jumpBufferCounter <= 0 && CurrentMovementInput.sqrMagnitude <= 0.01f;

        internal void SetBotMovement(Vector2 movement)
        {
            if(_core.IsBot) CurrentMovementInput = movement;
        }

        public void EnableInput()
        {
            if(_core.IsBot) return;
            DisableInput();
            InputEnabled = true;

            if(cameraPivot != null)
                SetPitch(initialPitch);

            if(_core.InputService != null)
            {
                _core.InputService.OnMovement        += OnMoveInput;
                _core.InputService.OnJump            += OnJumpInput;
                _core.InputService.OnMainAttack      += OnMainAttackInput;
                _core.InputService.OnSecondaryAttack += OnSecondaryAttackInput;
                _core.InputService.OnUltimate        += OnUltimateInput;
                _core.InputService.OnMobilitySkill   += OnMobilityInput;
            }

            _currentState.EnterState();
        }

        public void DisableInput()
        {
            InputEnabled = false;
            if(_core.InputService == null)
                return;

            _core.InputService.OnMovement        -= OnMoveInput;
            _core.InputService.OnJump            -= OnJumpInput;
            _core.InputService.OnMainAttack      -= OnMainAttackInput;
            _core.InputService.OnSecondaryAttack -= OnSecondaryAttackInput;
            _core.InputService.OnUltimate        -= OnUltimateInput;
            _core.InputService.OnMobilitySkill   -= OnMobilityInput;
        }

        private void Update()
        {
            if(!_core.IsInitialized || !_core.RealtimeView.isOwnedLocallySelf) return;

            if(_jumpBufferCounter > 0)
                _jumpBufferCounter -= Time.deltaTime;

            if(InputEnabled) UpdateLook();
            if(_roll > 0f && cameraPivot != null)
            {
                _roll                     = Mathf.MoveTowards(_roll, 0f, Time.deltaTime * 4f);
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            }
            _currentState.UpdateState();
        }

        private void UpdateLook()
        {
            if(cameraPivot == null || _core.InputService == null || _currentState == _states.Dead()
               || Cursor.lockState != CursorLockMode.Locked || !Application.isFocused || Time.timeScale == 0f)
                return;

            // Pointer delta is already accumulated per frame. Turn before calculating movement.
            Vector2 delta = _core.InputService.GetLookDelta();
            if(delta.x != 0f)
                transform.Rotate(Vector3.up, delta.x * lookSensitivity.x, Space.World);
            if(delta.y != 0f)
                SetPitch(_pitch - delta.y * lookSensitivity.y);
        }

        private void SetPitch(float pitch)
        {
            _pitch                    = Mathf.Clamp(pitch, pitchLimits.x, pitchLimits.y);
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

    #region Input Event Handlers
        private void OnMoveInput(Vector2 input) => CurrentMovementInput = input;
        private void OnJumpInput()
        {
            if(_core.CombatSystem != null && _core.CombatSystem.IsCasting) return;

            _jumpBufferCounter = JumpBufferTime;
        }
        private void OnMainAttackInput(bool      isPressed) => _core.CombatSystem?.SetMainAttackInput(isPressed);
        private void OnSecondaryAttackInput(bool isPressed) => _core.CombatSystem?.OnSecondaryAttackInput(isPressed);
        private void OnUltimateInput(bool        isPressed) => _core.CombatSystem?.OnUltimateInput(isPressed);
        private void OnMobilityInput()                      => _core.CombatSystem?.OnMobilityInput();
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
            AnimIDAnimX            = Animator.StringToHash("AnimX");
            AnimIDAnimZ            = Animator.StringToHash("AnimZ");
            AnimIDVerticalVelocity = Animator.StringToHash("VerticalVelocity");
            AnimIDIsGrounded       = Animator.StringToHash("IsGrounded");
            AnimIDJump             = Animator.StringToHash("Jump");
            AnimIDSpeedMultiplier  = Animator.StringToHash("AnimSpeedMultiplier");
            AnimIDIsMoving         = Animator.StringToHash("IsMoving");
        }

        public void TriggerDash()
        {
            if(_currentState != _states.Dead() && _currentState != _states.Dash())
                SwitchState(_states.Dash());
        }

        public void TriggerDeath()   => SwitchState(_states.Dead());
        public void TriggerRespawn() => SwitchState(_states.Grounded());
    }
}
