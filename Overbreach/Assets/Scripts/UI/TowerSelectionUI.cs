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

        public void SetVisible(bool isVisible)
        {
            if(contentRoot != null) contentRoot.SetActive(isVisible);
        }

        public void SelectArcherTower() => ConfirmBuild(TowerType.Archer);
        public void SelectMageTower()   => ConfirmBuild(TowerType.Mage);
        public void SelectBomberTower() => ConfirmBuild(TowerType.Bomber);

        public void CancelSelection()
        {
            _currentTargetSocket = null;
            _currentInstigator   = null;
            _uiService?.HideTowerSelection();
        }

        private void ConfirmBuild(TowerType selectedType)
        {
            if(_currentTargetSocket != null && _currentInstigator != null)
                _currentTargetSocket.BuildTower(selectedType, _currentInstigator);
            else
                Debug.LogWarning("[TowerSelectionUI] Target socket or instigator is null!");

            CancelSelection();
        }
    }
}
