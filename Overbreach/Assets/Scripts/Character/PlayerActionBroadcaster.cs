using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;

namespace Character
{
    public enum GameActionType { BuildTower = 1, UpgradeTower = 2 }

    [RequireComponent(typeof(RealtimeView))]
    public class PlayerActionBroadcaster : RealtimeComponent<PlayerActionModel>
    {
        public delegate void                    PlayerActionHandler(uint requesterClientID, GameActionType actionType, int targetSocketID, int extraData);
        public static event PlayerActionHandler OnGlobalActionRequested;

        private int _lastTriggerValue = 0;

        // UI BURAYI ÇAĞIRIR
        public void RequestBuildTower(int socketID, TowerType type)
        {
            if(!realtimeView.isOwnedLocallySelf) return;

            model.actionTypeID    = (int)GameActionType.BuildTower;
            model.targetNetworkID = socketID;
            model.extraData       = (int)type; // Kule tipi extraData olarak gönderilir
            model.actionTrigger++;
        }

        protected override void OnRealtimeModelReplaced(PlayerActionModel previousModel, PlayerActionModel currentModel)
        {
            if(previousModel != null)
                previousModel.actionTriggerDidChange -= OnTriggerChanged;

            if(currentModel != null)
            {
                currentModel.actionTriggerDidChange += OnTriggerChanged;
                _lastTriggerValue                   =  currentModel.actionTrigger;
            }
        }

        private void OnTriggerChanged(PlayerActionModel model, int value)
        {
            if(value == _lastTriggerValue) return;
            _lastTriggerValue = value;

            OnGlobalActionRequested?.Invoke((uint)realtimeView.ownerIDSelf, (GameActionType)model.actionTypeID, model.targetNetworkID, model.extraData);
        }
    }
}
