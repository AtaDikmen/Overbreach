using Character;
using Enums;
using Interfaces;
using TowerSystem;
using UnityEngine;

namespace UI
{
    public class TowerSelectionUI : MonoBehaviour
    {
        [SerializeField] private GameObject contentRoot;

        private TowerSocket   _currentTargetSocket;
        private CharacterCore _currentInstigator;
        private IUIService    _uiService;

        public void Initialize(TowerSocket socket, CharacterCore instigator, IUIService uiService)
        {
            _currentTargetSocket = socket;
            _currentInstigator   = instigator;
            _uiService           = uiService;
        }

        public void SetVisible(bool isVisible) => contentRoot?.SetActive(isVisible);

        public void SelectArcherTower() => RequestBuild(TowerType.Archer);
        public void SelectMageTower()   => RequestBuild(TowerType.Mage);
        public void SelectBomberTower() => RequestBuild(TowerType.Bomber);

        public void CancelSelection()
        {
            _currentTargetSocket = null;
            _currentInstigator   = null;
            _uiService?.HideTowerSelection();
        }

        private void RequestBuild(TowerType selectedType)
        {
            if(_currentTargetSocket != null && _currentInstigator != null)
            {
                var actionBroadcaster = _currentInstigator.GetComponent<PlayerActionBroadcaster>();
                if(actionBroadcaster != null)
                    actionBroadcaster.RequestBuildTower(_currentTargetSocket.SocketID, selectedType);
            }

            CancelSelection();
        }
    }
}
