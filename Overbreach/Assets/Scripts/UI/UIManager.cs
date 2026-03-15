using Character;
using Core.Managers;
using Interfaces;
using TowerSystem;
using UnityEngine;
using VContainer;

namespace UI
{
    public class UIManager : MonoBehaviour, IUIService
    {
        [Header("Managed Panels")]
        [SerializeField] private PlayerHUD playerHUD;
        [SerializeField] private TowerSelectionUI towerSelectionPanel;

        private GameManager _gameManager;

        [Inject]
        public void Construct(GameManager gameManager)
        {
            _gameManager = gameManager;
        }

        private void Start()
        {
            HideHUD();
            HideTowerSelection();

            if(_gameManager != null)
                _gameManager.OnLocalPlayerSpawned += HandleLocalPlayerSpawned;
        }

        private void OnDestroy()
        {
            if(_gameManager != null)
                _gameManager.OnLocalPlayerSpawned -= HandleLocalPlayerSpawned;
        }

        private void HandleLocalPlayerSpawned(CharacterCore localCharacterCore)
        {
            ShowHUD(localCharacterCore);
        }

        // --- IUIService Metotları ---

        public void ShowHUD(CharacterCore localCharacterCore)
        {
            if(playerHUD != null)
                playerHUD.Initialize(localCharacterCore);
        }

        public void HideHUD()
        {
            if(playerHUD != null) playerHUD.SetVisible(false);
        }

        public void ShowTowerSelection(TowerSocket targetSocket, CharacterCore instigator)
        {
            if(towerSelectionPanel != null)
            {
                towerSelectionPanel.Initialize(targetSocket, instigator, this);
                towerSelectionPanel.SetVisible(true);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }

        public void HideTowerSelection()
        {
            if(towerSelectionPanel != null) towerSelectionPanel.SetVisible(false);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }
}
