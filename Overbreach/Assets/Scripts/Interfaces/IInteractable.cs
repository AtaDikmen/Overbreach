using Character;
using Enums;
using UnityEngine;

namespace Interfaces
{
    public interface IInteractable
    {
        // Etkileşim metni (örn: "Build Tower", "Open Shop")
        string GetInteractionPrompt();
        
        // Etkileşime girildiğinde çağrılır
        void Interact(CharacterCore instigator);
        
        // Oyuncunun bu nesneyle etkileşime girip giremeyeceği (Takım kontrolü burada yapılır)
        bool CanInteract(Team playerTeam);
        
        Transform GetTransform();
    }
}
