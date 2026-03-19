using Character;
using Core;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using UI;
using UI.Modals;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace WarLord
{
    public class WarLord : MonoBehaviour, IInteractable
    {
        [Header("War Table Settings")]
        [SerializeField] private Team tableTeam;

        private UIManager      _uiManager;
        private EconomyManager _economyManager;
        private MinionDB       _minionDB;

        [Inject]
        public void Construct(UIManager uiManager, EconomyManager economyManager, MinionDB minionDB)
        {
            _uiManager      = uiManager;
            _economyManager = economyManager;
            _minionDB       = minionDB;
        }

        private void Start()
        {
            var scope = LifetimeScope.Find<GameLifetimeScope>();
            if(scope != null)
                scope.Container.Inject(this);
            else
                Debug.LogError("[WarLord] GameLifetimeScope bulunamadı!");
        }

        // --- IInteractable Implementation ---
        public string    GetInteractionPrompt() => "Savaş Lordu (E)";
        public Transform GetTransform()         => transform;

        public bool CanInteract(Team playerTeam)
        {
            // Sadece kendi takımının masasını açabilir
            return playerTeam == tableTeam;
        }

        public void Interact(CharacterCore instigator)
        {
            OpenWarLordModalAsync(instigator).Forget();
        }

        private async UniTaskVoid OpenWarLordModalAsync(CharacterCore instigator)
        {
            if(_uiManager == null || _economyManager == null) return;

            var modal = _uiManager.GetModal<WarLordModal>(UIModalType.WarLord);
            if(modal != null)
            {
                var selectedMinion = await modal.ShowAndAwaitSelectionAsync(_economyManager, instigator.PlayerTeam, _minionDB);

                if(selectedMinion.HasValue)
                {
                    var actionBroadcaster = instigator.GetComponent<PlayerActionBroadcaster>();
                    actionBroadcaster?.RequestSpawnSpecialMinion(selectedMinion.Value);
                }
            }
        }
    }
}
