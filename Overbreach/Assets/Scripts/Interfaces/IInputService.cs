using System;
using UnityEngine;

namespace Interfaces
{
    public interface IInputService
    {
        event Action<Vector2> OnMovement;
        event Action          OnJump;
        event Action<bool>    OnInteract;
        event Action<bool>    OnMainAttack;
        event Action<bool>    OnSecondaryAttack;
        event Action<bool>    OnUltimate;
        event Action          OnMobilitySkill;
        event Action          OnEscape;
        event Action<int>     OnPerkChoice;

        Vector2 GetLookDelta();
        bool    RecallPressed { get; }
        Vector2 MousePosition { get; }

        void EnableInput();
        void DisableInput();
        void SetSettingsOpen(bool open);
    }
}
