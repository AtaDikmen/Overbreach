using Character;
using Core;
using Core.Managers;
using Core.Systems;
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

        private UIManager             _uiManager;
        private GameplayActionManager _actions;

        public int SocketID => socketID;

        internal Team Occupant => model != null && (SocketState)model.stateID == SocketState.Occupied
            ? (Team)model.teamID : Team.Neutral;

        public bool AllowsGate(Team team) => team != Team.Neutral && model != null &&
                                             model.teamID == (int)team && model.stateID != (int)SocketState.Destroyed;

        [Inject]
        public void Construct(UIManager uiManager, GameplayActionManager actions)
        {
            _uiManager = uiManager;
            _actions   = actions;
            if(isActiveAndEnabled) _actions.RegisterSocket(this);
        }

        private void OnEnable()
        {
            if(_actions != null) _actions.RegisterSocket(this);
        }

        private void OnDisable()
        {
            if(_actions != null) _actions.UnregisterSocket(this);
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

        public string    PromptKey      => "BuildTower";
        public Transform GetTransform() => transform;

        public bool CanInteract(Team playerTeam)
        {
            if(model == null) return false;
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
            if(_uiManager == null) return;

            var modal = _uiManager.GetModal<TowerSelectionModal>(UIModalType.TowerSelection);
            if(modal != null)
            {
                var selectedType = await modal.ShowAndAwaitSelectionAsync(instigator.PlayerTeam);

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
        public bool IsOccupiedBy(Team team, TowerType type) =>
            model != null && model.stateID == (int)SocketState.Occupied &&
            model.teamID == (int)team && model.towerTypeID == (int)type;

        public bool TryOccupyByHost(Team team, TowerType type)
        {
            if(!MatchAuthorityManager.IsHost(realtime) || model == null || !CanInteract(team)) return false;

            realtimeView.RequestOwnership();
            model.towerTypeID = (int)type;
            model.teamID      = (int)team;
            model.stateID     = (int)SocketState.Occupied;
            return true;
        }

        // Düşman tarafından kule yıkıldığında çağrılır
        public void MarkAsDestroyed()
        {
            if(!MatchAuthorityManager.IsHost(realtime)) return;

            model.stateID = (int)SocketState.Destroyed;
        }

        // Oyuncu kuleyi kendisi bilerek yıktığında (Demolish) çağrılır
        public void MarkAsEmpty()
        {
            if(!MatchAuthorityManager.IsHost(realtime)) return;

            // Kule yıkıldığında soket tekrar inşa edilebilir duruma gelsin
            model.stateID     = (int)SocketState.Empty;
            model.towerTypeID = 0;
        }
    }
}
