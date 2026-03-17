using Character;
using Core;
using Enums;
using Interfaces;
using Models;
using Normal.Realtime;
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

        private IUIService _uiService;

        public int SocketID => socketID;

        [Inject]
        public void Construct(IUIService uiService)
        {
            _uiService = uiService;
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

            if(_uiService != null)
                _uiService.ShowTowerSelection(this, instigator);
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

        // TowerController yıkıldığında bu metodu çağırır.
        // Otorite Host'ta olduğu için mülkiyeti istemesine gerek yok, direkt modeli değiştirir.
        public void MarkAsDestroyed()
        {
            if(realtime.clientID != 0) return; // Sadece host değiştirebilir!

            model.stateID = (int)SocketState.Destroyed;
        }
    }
}
