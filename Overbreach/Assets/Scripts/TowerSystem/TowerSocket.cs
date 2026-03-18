using Character;
using Core;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using Models;
using Normal.Realtime;
using UI;
using UI.Modals;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace TowerSystem
{
    public class TowerSocket : RealtimeComponent<TowerSocketModel>, IInteractable
    {
        [Header("Socket Configuration")]
        [SerializeField] private int socketID;
        [SerializeField] private Team      initialTeam = Team.Neutral;
        public                   Transform towerAttachPoint;

        [Header("Visuals")]
        [SerializeField] private GameObject socketVisual;
        [SerializeField] private GameObject destroyedVisual;

        private UIManager      _uiManager;
        private EconomyManager _economyManager;

        public int SocketID => socketID;

        [Inject]
        public void Construct(UIManager uiManager, EconomyManager economyManager)
        {
            _uiManager      = uiManager;
            _economyManager = economyManager;
        }

        private void Start()
        {
            var scope = LifetimeScope.Find<GameLifetimeScope>();
            if(scope != null)
                scope.Container.Inject(this);
            else
                Debug.LogError("[TowerSocket] GameLifetimeScope bulunamadı! Injection yapılamadı.");
        }

        protected override void OnRealtimeModelReplaced(TowerSocketModel previousModel, TowerSocketModel currentModel)
        {
            if(previousModel != null)
                previousModel.stateIDDidChange -= OnStateChanged;

            if(currentModel != null)
            {
                if(currentModel.isFreshModel)
                {
                    currentModel.teamID  = (int)initialTeam;
                    currentModel.stateID = (int)SocketState.Empty;
                }

                UpdateSocketState();
                currentModel.stateIDDidChange += OnStateChanged;
            }
        }

        private void OnStateChanged(TowerSocketModel model, int value) => UpdateSocketState();

        private void UpdateSocketState()
        {
            var state = (SocketState)model.stateID;
            socketVisual.SetActive(state == SocketState.Empty);
            destroyedVisual.SetActive(state == SocketState.Destroyed);
        }

        // --- IInteractable Implementation ---

        public string    GetInteractionPrompt() => model.stateID == (int)SocketState.Empty ? "Build Tower (E)" : "Socket Full";
        public Transform GetTransform()         => transform;

        public bool CanInteract(Team playerTeam)
        {
            var  socketTeam  = (Team)model.teamID;
            bool teamAllowed = socketTeam == Team.Neutral || socketTeam == playerTeam;
            return teamAllowed && model.stateID == (int)SocketState.Empty;
        }

        public void Interact(CharacterCore instigator)
        {
            if(model.stateID != (int)SocketState.Empty) return;

            OpenTowerModalAsync(instigator).Forget();
        }

        private async UniTaskVoid OpenTowerModalAsync(CharacterCore instigator)
        {
            if(_uiManager == null || _economyManager == null) return;

            var modal = _uiManager.GetModal<TowerSelectionModal>(UIModalType.TowerSelection);
            if(modal != null)
            {
                // Seçimi bekle
                var selectedType = await modal.ShowAndAwaitSelectionAsync(_economyManager, instigator.PlayerTeam);

                // Eğer oyuncu Cancel yapmadıysa inşa emrini gönder
                if(selectedType.HasValue)
                {
                    var actionBroadcaster = instigator.GetComponent<PlayerActionBroadcaster>();
                    if(actionBroadcaster != null)
                        actionBroadcaster.RequestBuildTower(SocketID, selectedType.Value);
                }
            }
        }

        // --- Host Helper Methods ---

        // Host kuleyi spawnladığında bu soketin state'ini günceller
        public void SetOccupiedByHost(Team team, TowerType type)
        {
            if(realtime.clientID != 0) return;

            realtimeView.RequestOwnership();
            model.towerTypeID = (int)type;
            model.teamID      = (int)team;
            model.stateID     = (int)SocketState.Occupied;
        }

        // Düşman tarafından kule yıkıldığında çağrılır
        public void MarkAsDestroyed()
        {
            if(realtime.clientID != 0) return;

            model.stateID = (int)SocketState.Destroyed;
        }

        // Oyuncu kuleyi kendisi bilerek yıktığında (Demolish) çağrılır
        public void MarkAsEmpty()
        {
            if(realtime.clientID != 0) return;

            // Kule yıkıldığında soket tekrar inşa edilebilir duruma gelsin
            model.stateID     = (int)SocketState.Empty;
            model.towerTypeID = 0;
        }
    }
}
