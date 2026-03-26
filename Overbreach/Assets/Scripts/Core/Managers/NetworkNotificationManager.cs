using System;
using Audio;
using Enums;
using Models;
using Normal.Realtime;
using UI;
using UI.PopUps;
using VContainer;

namespace Core.Managers
{
    public class NetworkNotificationManager : RealtimeComponent<NotificationModel>
    {
        // UI tarafının dinleyeceği lokal event
        public event Action<NotificationType, Team> OnNotificationReceived;

        private NarratorManager _narrator;
        private GameManager     _gameManager;
        private UIManager       _uiManager;

        [Inject]
        public void Construct(NarratorManager narrator, GameManager gameManager, UIManager uiManager)
        {
            _narrator    = narrator;
            _gameManager = gameManager;
            _uiManager   = uiManager;
        }

        // --- SENDER (Sadece Olayı Yapan / Host Çağırır) ---
        public void BroadcastNotification(NotificationType type, Team actionTeam)
        {
            if(model == null) return;

            model.notificationType = (int)type;
            model.teamId           = (int)actionTeam;
            model.triggerCounter++;
        }

        // --- RECEIVER (Tüm İstemcilerde Çalışır) ---
        protected override void OnRealtimeModelReplaced(NotificationModel previousModel, NotificationModel currentModel)
        {
            if(previousModel != null)
                previousModel.triggerCounterDidChange -= OnTriggered;

            if(currentModel != null)
                currentModel.triggerCounterDidChange += OnTriggered;
        }

        private void OnTriggered(NotificationModel model, int value)
        {
            var type = (NotificationType)model.notificationType;
            var team = (Team)model.teamId;

            OnNotificationReceived?.Invoke(type, team);

            var notificationPopUp = _uiManager.GetPopUp<NotificationPopUp>(UIPopUpType.Notification);
            notificationPopUp?.TriggerNotification(type, team);

            TriggerNarrator(type, team);
        }

        private void TriggerNarrator(NotificationType type, Team actionTeam)
        {
            if(_narrator == null) return;

            Team myTeam = _gameManager.LocalPlayerTeam;

            // Kule yıkımı dışındaki olaylarda, eğer eylemi biz yaptıysak sessiz kal (sadece rakip uyarısı)
            if(actionTeam == myTeam && type != NotificationType.TowerDestroyed)
                return;

            var soundToPlay = type switch
                              {
                                  NotificationType.TowerDestroyed     => SoundType.Narrator_OnTowerDestroyed,
                                  NotificationType.GolemSpawned       => SoundType.Narrator_OnGolemSpawn,
                                  NotificationType.HealerDroneSpawned => SoundType.Narrator_OnHealerSpawn,
                                  NotificationType.CaraxesSpawned     => SoundType.Narrator_OnCaraxesSpawn,
                                  _                                   => SoundType.None
                              };

            if(soundToPlay != SoundType.None)
                _narrator.QueueAnnouncement(soundToPlay);
        }
    }
}
