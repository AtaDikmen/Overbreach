using UnityEngine;
using Core.Managers;
using VContainer;

namespace UI
{
    public class ClassSelectionUI : MonoBehaviour
    {
        private GameManager _gameManager;

        [SerializeField] private GameObject contentRoot;

        [Inject]
        public void Construct(GameManager gameManager)
        {
            _gameManager = gameManager;
        }

        public void SetVisible(bool isVisible)
        {
            if(contentRoot != null) contentRoot.SetActive(isVisible);

            if(isVisible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible   = true;
            }
        }

        public void SelectWarrior() => AttemptSpawn(0);
        public void SelectArcher()  => AttemptSpawn(1);
        public void SelectMage()    => AttemptSpawn(2);

        private void AttemptSpawn(int index)
        {
            if(_gameManager != null)
                _gameManager.SpawnPlayer(index);
            else
                Debug.LogError("[ClassSelectionUI] GameManager inject edilmemiş!");
        }
    }
}
