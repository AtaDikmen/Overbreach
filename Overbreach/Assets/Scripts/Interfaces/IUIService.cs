using Character;

namespace Interfaces
{
    public interface IUIService
    {
        void ShowClassSelection();
        void HideClassSelection();
        void ShowHUD(HealthController localPlayerHealth);
        void HideHUD();
    }
}
