using System;
using Helpers;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Inputs
{
    public class InputManager : SingletonMonoBehaviour<InputManager>
    {
        private InputActions _inputAction;

        public Action<Vector2> OnMovement;
        public Action<bool>    OnSprint;
        public Action          OnJump;
        public Action<bool>    OnInteract;
        public Action<int>     OnAlphaNumberPressed;
        public Action<float>   OnScroll;

        public event Action<bool> OnMainAttack;
        public event Action<bool> OnSecondaryAttack;
        public event Action       OnUltimate;

        protected override void Awake()
        {
            base.Awake();
            _inputAction = new InputActions();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            RegisterEvents();
            _inputAction.Player.Enable();
        }

        private void RegisterEvents()
        {
            _inputAction.Player.Move.performed += ctx => OnMovement?.Invoke(ctx.ReadValue<Vector2>());
            _inputAction.Player.Move.canceled  += ctx => OnMovement?.Invoke(Vector2.zero);

            _inputAction.Player.Jump.performed += _ => OnJump?.Invoke();

            _inputAction.Player.Sprint.performed += _ => OnSprint?.Invoke(true);
            _inputAction.Player.Sprint.canceled  += _ => OnSprint?.Invoke(false);

            _inputAction.Player.Interact.performed += _ => OnInteract?.Invoke(true);
            _inputAction.Player.Interact.canceled  += _ => OnInteract?.Invoke(false);

            _inputAction.Player.AlphaNumbers.performed += ctx => OnAlphaNumberPressed?.Invoke(Mathf.RoundToInt(ctx.ReadValue<float>()));

            _inputAction.Player.Attack.performed          += _ => OnMainAttack?.Invoke(true);
            _inputAction.Player.Attack.canceled           += _ => OnMainAttack?.Invoke(false);
            _inputAction.Player.SecondaryAttack.performed += _ => OnSecondaryAttack?.Invoke(true);
            _inputAction.Player.SecondaryAttack.canceled  += _ => OnSecondaryAttack?.Invoke(false);
            _inputAction.Player.Ultimate.performed        += _ => OnUltimate?.Invoke();

            _inputAction.Player.Scroll.performed += ctx => OnScroll?.Invoke(ctx.ReadValue<Vector2>().y);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _inputAction.Player.Disable();
        }

        public Vector2 GetLookDelta() => _inputAction.Player.Look.ReadValue<Vector2>();
        public Vector2 MousePosition  => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
    }
}
