using Character;
using Core.Managers;
using Interfaces;
using UnityEngine;
using VContainer;

namespace UI
{
    public class UIManager : MonoBehaviour, IUIService
    {
        [Header("Managed Panels")]
        [SerializeField] private ClassSelectionUI classSelectionPanel;
        [SerializeField] private PlayerHUD playerHUD;

        private GameManager _gameManager;

        [Inject]
        public void Construct(GameManager gameManager)
        {
            _gameManager = gameManager;
        }

        private void Start()
        {
            HideHUD();
            HideClassSelection();

            if(_gameManager != null)
            {
                _gameManager.OnLocalPlayerSpawned += HandleLocalPlayerSpawned;
                _gameManager.OnConnectionSuccess  += HandleConnectionSuccess;

                if(_gameManager.IsConnected)
                    HandleConnectionSuccess();
            }
        }

        private void OnDestroy()
        {
            if(_gameManager != null)
            {
                _gameManager.OnLocalPlayerSpawned -= HandleLocalPlayerSpawned;
                _gameManager.OnConnectionSuccess  -= HandleConnectionSuccess;
            }
        }

        private void HandleConnectionSuccess()
        {
            ShowClassSelection();
        }

        private void HandleLocalPlayerSpawned(HealthController localPlayerHealth)
        {
            HideClassSelection();
            ShowHUD(localPlayerHealth);
        }

        // --- IUIService Metotları ---

        public void ShowClassSelection()
        {
            if(classSelectionPanel != null)
                classSelectionPanel.SetVisible(true);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }

        public void HideClassSelection()
        {
            if(classSelectionPanel != null) classSelectionPanel.SetVisible(false);
        }

        public void ShowHUD(HealthController localPlayerHealth)
        {
            if(playerHUD != null)
                playerHUD.Initialize(localPlayerHealth);
        }

        public void HideHUD()
        {
            if(playerHUD != null) playerHUD.SetVisible(false);
        }
    }
}
