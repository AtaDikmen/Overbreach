using Character;
using Enums;
using UnityEngine;

namespace Interfaces
{
    public interface IInteractable
    {
        string GetInteractionPrompt();
        
        void Interact(CharacterCore instigator);
        
        bool CanInteract(Team playerTeam);
        
        Transform GetTransform();
    }
}
