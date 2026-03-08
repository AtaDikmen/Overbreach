using System;
using UnityEngine;

namespace Interfaces
{
    public interface IInputService
    {
        event Action<Vector2> OnMovement;
        event Action<bool>    OnSprint;
        event Action          OnJump;
        event Action<bool>    OnInteract;
        event Action<bool>    OnMainAttack;
        event Action<bool>    OnSecondaryAttack;
        event Action          OnUltimate;

        Vector2 GetLookDelta();
        Vector2 MousePosition { get; }

        void EnableInput();
        void DisableInput();
    }
}
