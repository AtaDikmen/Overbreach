using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;

namespace Character
{
    public enum GameActionType { BuildTower = 1, UpgradeTower = 2, DestroyTower = 3, SpawnSpecialMinion = 4, QueueSpecialMinion = 5 }

    [RequireComponent(typeof(RealtimeView))]
    public class PlayerActionBroadcaster : RealtimeComponent<PlayerActionModel>
    {
        public delegate void PlayerActionHandler(uint requesterClientID, GameActionType actionType, int targetID, int extraData);

        public static event PlayerActionHandler OnGlobalActionRequested;

        private int _lastTriggerValue = 0;

        public void RequestBuildTower(int socketID, TowerType type)
        {
            SendAction(GameActionType.BuildTower, socketID, (int)type);
        }

        public void RequestUpgradeTower(int entityID, int expectedLevel)
        {
            SendAction(GameActionType.UpgradeTower, entityID, expectedLevel);
        }

        public void RequestDestroyTower(int entityID, int expectedLevel)
        {
            SendAction(GameActionType.DestroyTower, entityID, expectedLevel);
        }

        public void RequestSpawnSpecialMinion(MinionType minionType, LaneType lane, bool nextWave)
        {
            SendAction(nextWave ? GameActionType.QueueSpecialMinion : GameActionType.SpawnSpecialMinion, (int)lane, (int)minionType);
        }

        private void SendAction(GameActionType actionType, int targetNetworkID, int extraData)
        {
            if(!realtimeView.isOwnedLocallySelf) return;

            model.actionTypeID    = (int)actionType;
            model.targetNetworkID = targetNetworkID;
            model.extraData       = extraData;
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
