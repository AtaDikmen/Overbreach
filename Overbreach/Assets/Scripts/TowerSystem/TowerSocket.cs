using System.Collections.Generic;
using Character;
using Core;
using Enums;
using Interfaces;
using Models;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace TowerSystem
{
    public class TowerSocket : RealtimeComponent<TowerSocketModel>, IInteractable
    {
        [Header("Settings")]
        [SerializeField] private Team initialTeam = Team.Neutral;
        [SerializeField] private Transform towerAttachPoint;

        [Header("Tower Prefabs")]
        [SerializeField] private List<GameObject> towerPrefabs;

        [Header("Visuals")]
        [SerializeField] private GameObject socketVisual;
        [SerializeField] private GameObject destroyedVisual;

        private IUIService _uiService;

        [Inject]
        public void Construct(IUIService uiService)
        {
            _uiService = uiService;
        }

        private void Awake()
        {
            var scope = VContainer.Unity.LifetimeScope.Find<GameLifetimeScope>();
            if(scope != null) scope.Container.Inject(this);
        }

        protected override void OnRealtimeModelReplaced(TowerSocketModel previousModel, TowerSocketModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.stateIDDidChange -= OnStateChanged;
            }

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

        // --- Event Callbacks ---

        private void OnStateChanged(TowerSocketModel model, int value)
        {
            UpdateSocketState();
        }

        private void UpdateSocketState()
        {
            SocketState state = (SocketState)model.stateID;

            socketVisual.SetActive(false);
            destroyedVisual.SetActive(false);

            switch(state)
            {
                case SocketState.Empty:
                    socketVisual.SetActive(true);
                    break;
                case SocketState.Destroyed:
                    destroyedVisual.SetActive(true);
                    break;
            }
        }

        // --- IInteractable Implementation ---

        public string GetInteractionPrompt()
        {
            return model.stateID == (int)SocketState.Empty ? "Build Tower (E)" : "Socket Full";
        }
        
        public void MarkAsDestroyed()
        {
            if (!realtimeView.isOwnedLocallySelf)
                realtimeView.RequestOwnership();

            model.stateID = (int)SocketState.Destroyed;
        }

        public bool CanInteract(Team playerTeam)
        {
            Team socketTeam  = (Team)model.teamID;
            bool teamAllowed = socketTeam == Team.Neutral || socketTeam == playerTeam;
            
            bool isEmpty     = model.stateID == (int)SocketState.Empty;
            return teamAllowed && isEmpty;
        }

        public void Interact(CharacterCore instigator)
        {
            if(model.stateID != (int)SocketState.Empty) return;

            if(_uiService != null)
                _uiService.ShowTowerSelection(this, instigator);
            else
                Debug.LogError("[TowerSocket] IUIService bulunamadı! Menü açılamıyor.");
        }

        public void BuildTower(TowerType type, CharacterCore instigator)
        {
            realtimeView.RequestOwnership();

            model.towerTypeID = (int)type;
            model.teamID      = (int)instigator.PlayerTeam;
            model.stateID     = (int)SocketState.Occupied;

            SpawnTowerNetworked(instigator.PlayerTeam, type);
            Debug.Log($"<color=green>{type} Tower Built by {instigator.name}</color>");
        }

        private void SpawnTowerNetworked(Team team, TowerType type)
        {
            int index = (int)type - 1;
            if(index < 0 || index >= towerPrefabs.Count)
            {
                Debug.LogError("Geçersiz Kule Tipi veya Prefab eksik!");
                return;
            }

            var towerPrefab = towerPrefabs[index];

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient            = true,
                              preventOwnershipTakeover = false,
                              destroyWhenOwnerLeaves   = false,
                              useInstance              = realtimeView.realtime
                          };

            string resourcePath = "Towers/" + towerPrefab.name;

            GameObject towerObj = Realtime.Instantiate(
                resourcePath,
                towerAttachPoint.position,
                towerAttachPoint.rotation,
                options
            );

            var netData = towerObj.GetComponent<TowerNetworkData>();
            netData.Team = team;

            var controller = towerObj.GetComponent<TowerController>();
            controller.InitializeTower(team);
            controller.SetSocket(this);
        }

        public Transform GetTransform() => transform;
    }
}
