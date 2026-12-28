using System;
using Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Inputs
{
    public class InputManager : IInputService, IDisposable
    {
        public const     string       BindingsKey = "KeyboardBindings.v1";
        private readonly InputActions _inputActions;

        public event Action<Vector2> OnMovement;
        public event Action          OnJump;
        public event Action<bool>    OnInteract;
        public event Action<bool>    OnMainAttack;
        public event Action<bool>    OnSecondaryAttack;
        public event Action<bool>    OnUltimate;
        public event Action          OnMobilitySkill;
        public event Action          OnEscape;
        public event Action<int>     OnPerkChoice;

        public InputManager()
        {
            _inputActions = new InputActions();
            LoadBindings(_inputActions);
            RegisterEvents();
            EnableInput();
        }

        private void RegisterEvents()
        {
            _inputActions.Player.Move.performed += ctx => OnMovement?.Invoke(ctx.ReadValue<Vector2>());
            _inputActions.Player.Move.canceled  += _ => OnMovement?.Invoke(Vector2.zero);

            _inputActions.Player.Jump.performed += _ => OnJump?.Invoke();

            _inputActions.Player.Attack.performed += _ => OnMainAttack?.Invoke(true);
            _inputActions.Player.Attack.canceled  += _ => OnMainAttack?.Invoke(false);

            _inputActions.Player.SecondaryAttack.performed += _ => OnSecondaryAttack?.Invoke(true);
            _inputActions.Player.SecondaryAttack.canceled  += _ => OnSecondaryAttack?.Invoke(false);

            _inputActions.Player.Ultimate.performed += _ => OnUltimate?.Invoke(true);
            _inputActions.Player.Ultimate.canceled  += _ => OnUltimate?.Invoke(false);

            _inputActions.Player.MobilitySkill.performed += _ => OnMobilitySkill?.Invoke();

            _inputActions.Player.Interact.performed += _ => OnInteract?.Invoke(true);
            _inputActions.Player.Interact.canceled  += _ => OnInteract?.Invoke(false);

            _inputActions.Player.Escape.performed += _ => OnEscape?.Invoke();
            _inputActions.Player.AlphaNumbers.performed += ctx =>
            {
                int digit = Mathf.RoundToInt(ctx.ReadValue<float>());
                if(digit is 1 or 2) OnPerkChoice?.Invoke(digit - 1);
            };
        }

        public Vector2 GetLookDelta() => _inputActions.Player.Look.ReadValue<Vector2>();
        public bool    RecallPressed  => _inputActions.Player.Recall.enabled && _inputActions.Player.Recall.WasPressedThisFrame();

        public Vector2 MousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        public void EnableInput()  => _inputActions.Player.Enable();
        public void DisableInput() => _inputActions.Player.Disable();

        public static void LoadBindings(InputActions actions)
        {
            if(PlayerPrefs.HasKey(BindingsKey))
                actions.asset.LoadBindingOverridesFromJson(PlayerPrefs.GetString(BindingsKey));
            else
                actions.asset.RemoveAllBindingOverrides();
        }

        public void SetSettingsOpen(bool open)
        {
            if(open)
            {
                foreach(var action in _inputActions.Player.Get().actions)
                    if(action != _inputActions.Player.Escape)
                        action.Disable();
                return;
            }
            LoadBindings(_inputActions);
            EnableInput();
        }

        public void Dispose()
        {
            _inputActions.Player.Disable();
            _inputActions.Dispose();
        }
    }
}
