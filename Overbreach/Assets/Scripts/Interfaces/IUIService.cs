using Character;
using Enums;
using TowerSystem;

namespace Interfaces
{
    public interface IUIService
    {
        void ShowHUD(CharacterCore localCharacterCore);
        void HideHUD();
        void ShowTowerSelection(TowerSocket targetSocket, CharacterCore instigator);
        void HideTowerSelection();
        void ShowCountdown(int     seconds);
        void ShowGameEndPanel(Team winningTeam, Team playerTeam);
    }
}
