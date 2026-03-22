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

            switch(type)
            {
                case NotificationType.TowerDestroyed:
                    // Rakip kuleyi yıktıysak sevinç, bizim kulemiz yıkıldıysa uyarı
                    // SoundType towerSound = (actionTeam == myTeam) ? SoundType.Narrator_OnTowerBuild : SoundType.Narrator_OnDeath; // Uygun sesleri buraya bağlayabilirsin
                    // _narrator.QueueAnnouncement(towerSound);
                    break;

                case NotificationType.GolemSpawned:
                    // Rakip golem çıkardıysa uyar, biz çıkardıysak sessiz kal veya "Golem sahada!" de
                    if(actionTeam != myTeam)
                        _narrator.QueueAnnouncement(SoundType.Narrator_OnGolemSpawn);
                    break;

                case NotificationType.ResourceCaptured:
                    // İleride buraya ses eklenebilir
                    break;
            }
        }
    }
}
