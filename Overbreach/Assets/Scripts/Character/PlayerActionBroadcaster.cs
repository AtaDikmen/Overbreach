using Core.Managers;
using Core.Systems;
using VContainer;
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
        [Inject] private MatchManager          _match;
        [Inject] private GameplayActionManager _actions;
        private          CharacterCore         _hero;

        private void Awake() => _hero = GetComponent<CharacterCore>();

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
            if(model == null || !_hero || !_hero.IsLocalHuman || !_match ||
               _match.CurrentState != MatchState.InGame || _hero.HealthController.IsDead ||
               model.pending.Count >= 8 || !realtime.connected) return;
            uint id = (uint)++model.sequence;
            model.pending.Add(id, new PlayerOrder
                                  {
                                      action = (int)actionType, target    = targetNetworkID, extra = extraData,
                                      sentAt = realtime.room.time, client = realtime.clientID
                                  });
        }

        private void Update()
        {
            if(model == null || model.pending.Count == 0 || !_hero || !_match ||
               _match.State == null || !_match.State.seats.TryGetValue((uint)_hero.ParticipantId, out var seat)) return;

            // Keep unacknowledged orders on the avatar so the next host sees them too.
            if(_match.CanSimulate && _actions && _actions.Ready)
            {
                uint next = (uint)seat.lastOrder + 1;
                if(model.pending.TryGetValue(next, out var order))
                {
                    double age = realtime.room.time - order.sentAt;
                    if(age >= -1 && age <= MatchAuthorityManager.TimeoutSeconds &&
                       order.client == seat.controller && order.client == realtimeView.ownerIDSelf)
                        _actions.HandleActionRequest(_hero, seat, (GameActionType)order.action, order.target, order.extra);
                    seat.lastOrder = (int)next;
                }
            }

            if(!realtimeView.isOwnedLocallySelf) return;
            uint done = 0;
            foreach(var pair in model.pending)
                if(pair.Key <= seat.lastOrder)
                {
                    done = pair.Key;
                    break;
                }
            if(done != 0) model.pending.Remove(done);
        }
    }
}
