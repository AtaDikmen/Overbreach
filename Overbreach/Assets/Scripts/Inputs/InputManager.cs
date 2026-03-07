using System;
using Helpers;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Inputs
{
    public class InputManager : SingletonMonoBehaviour<InputManager>
    {
        private InputActions _inputAction;

        #region General Inputs
        public static Action<bool> Escape;
        public static Action       Mute;
        #endregion

        #region Player Inputs
        public static Action<Vector2> Movement;
        public static Action<bool>    Sprint;
        public static Action          Jump;
        public static Action<bool>    Interact;
        public static Action<int>     AlphaNumberPressed;
        public static Action<float>   Scroll;
        #endregion


        // #region Editor Inputs
        // #endregion


        protected override void Awake()
        {
            base.Awake();
            _inputAction = new InputActions();
        }

        /*
        protected override void OnEnable()
        {
            base.OnEnable();

            InputAction.General.Espace.performed += OnEscape;
            InputAction.General.Mute.performed   += OnMute;

            InputAction.Player.Movement.performed += OnMovementPerformed;
            InputAction.Player.Movement.canceled  += OnMovementCanceled;

            InputAction.Player.Jump.performed += OnJump;

            InputAction.Player.Sprint.performed += OnSprintPerformed;
            InputAction.Player.Sprint.canceled  += OnSprintCanceled;

            InputAction.Player.Interact.performed += OnInteractPerformed;
            InputAction.Player.Interact.canceled  += OnInteractCanceled;

            InputAction.Player.Grab.performed += OnGrabPerformed;
            InputAction.Player.Grab.canceled  += OnGrabCanceled;

            InputAction.Player.UltraGrabUseItem.performed += OnUltraGrabUseItemPerformed;
            InputAction.Player.UltraGrabUseItem.canceled  += OnUltraGrabUseItemCanceled;

            InputAction.Player.Throw.performed += OnThrowPerformed;
            InputAction.Player.Throw.canceled  += OnThrowCanceled;

            InputAction.Player.AlphaNumbers.performed += OnAlphaNumbersPerformed;

            InputAction.Player.Crouch.performed += CrouchPerformed;
            InputAction.Player.Crouch.canceled  += CrouchCanceled;

            InputAction.Player.FingerPoint.performed += FingerPointPerformed;

            InputAction.Player.RevivePrincess.performed += OnRevivePrincess;

            InputAction.Editor.Checkpoint.performed    += OnCheckpoint;
            InputAction.Editor.ResetPrincess.performed += OnResetPrincess;

            InputAction.General.Enable();
            InputAction.Player.Enable();
            InputAction.Editor.Enable();
        }

        private void Update()
        {
            if(Mouse.current != null)
            {
                var scrollValue = Mouse.current.scroll.ReadValue().y;
                if(Mathf.Abs(scrollValue) > 0.01f)
                {
                    Scroll?.Invoke(scrollValue);
                }
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ResetInputState();

            InputAction.General.Disable();
            InputAction.Player.Disable();
            InputAction.Editor.Disable();

            InputAction.General.Espace.performed -= OnEscape;
            InputAction.General.Mute.performed   -= OnMute;

            InputAction.Player.Movement.performed -= OnMovementPerformed;
            InputAction.Player.Movement.canceled  -= OnMovementCanceled;

            InputAction.Player.Jump.performed -= OnJump;

            InputAction.Player.Sprint.performed -= OnSprintPerformed;
            InputAction.Player.Sprint.canceled  -= OnSprintCanceled;

            InputAction.Player.Interact.performed -= OnInteractPerformed;
            InputAction.Player.Interact.canceled  -= OnInteractCanceled;

            InputAction.Player.Grab.performed -= OnGrabPerformed;
            InputAction.Player.Grab.canceled  -= OnGrabCanceled;

            InputAction.Player.UltraGrabUseItem.performed -= OnUltraGrabUseItemPerformed;
            InputAction.Player.UltraGrabUseItem.canceled  -= OnUltraGrabUseItemCanceled;

            InputAction.Player.Throw.performed -= OnThrowPerformed;
            InputAction.Player.Throw.canceled  -= OnThrowCanceled;

            InputAction.Player.AlphaNumbers.performed -= OnAlphaNumbersPerformed;

            InputAction.Player.Crouch.performed -= CrouchPerformed;
            InputAction.Player.Crouch.canceled  -= CrouchCanceled;

            InputAction.Player.FingerPoint.performed    -= FingerPointPerformed;
            InputAction.Player.RevivePrincess.performed += OnRevivePrincess;

            InputAction.Editor.Checkpoint.performed    -= OnCheckpoint;
            InputAction.Editor.ResetPrincess.performed -= OnResetPrincess;
        }
        */


        #region General Input Handlers
        private void OnEscape(InputAction.CallbackContext context) => Escape?.Invoke(context.performed);
        private void OnMute(InputAction.CallbackContext   context) => Mute?.Invoke();
        #endregion


        #region Player Input Handlers
        private void OnMovementPerformed(InputAction.CallbackContext context) => Movement?.Invoke(context.ReadValue<Vector2>());
        private void OnMovementCanceled(InputAction.CallbackContext  context) => Movement?.Invoke(Vector2.zero);

        private void OnJump(InputAction.CallbackContext context) => Jump?.Invoke();

        private void OnSprintPerformed(InputAction.CallbackContext context) => Sprint?.Invoke(true);
        private void OnSprintCanceled(InputAction.CallbackContext  context) => Sprint?.Invoke(false);

        private void OnInteractPerformed(InputAction.CallbackContext context) => Interact?.Invoke(true);
        private void OnInteractCanceled(InputAction.CallbackContext  context) => Interact?.Invoke(false);

        private void OnAlphaNumbersPerformed(InputAction.CallbackContext context)
        {
            var value = Mathf.RoundToInt(context.ReadValue<float>());
            AlphaNumberPressed?.Invoke(value);
        }
        #endregion


        // #region Editor Input Handlers
        // #endregion


        private void ResetInputState()
        {
            Movement?.Invoke(Vector2.zero);
        }

        public static Vector2 MousePosition
        {
            get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; }
        }

        public Vector2 GetLookDelta()
        {
            return _inputAction.Player.Look.ReadValue<Vector2>();
        }

        public void DisableAllMaps()
        {
            // InputAction.Editor.Disable();
            // InputAction.Player.Disable();
            // InputAction.General.Disable();
        }

        public void EnableAllMaps()
        {
            // InputAction.Editor.Enable();
            // InputAction.Player.Enable();
            // InputAction.General.Enable();
        }
    }
}
