using UnityEngine;
using Core.Managers;

namespace UI
{
    public class ClassSelectionUI : MonoBehaviour
    {
        [SerializeField] private GameManager _gameManager;

        public void SelectWarrior() => _gameManager.SpawnPlayer(0);
        public void SelectArcher()  => _gameManager.SpawnPlayer(1);
        public void SelectMage()    => _gameManager.SpawnPlayer(2);
    }
}
