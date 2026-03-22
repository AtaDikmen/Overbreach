using System.Collections.Generic;
using Enums;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using Cysharp.Threading.Tasks;

namespace UI.PopUps
{
    public class NotificationPopUp : UIPopUp
    {
        public override UIPopUpType PopUpType => UIPopUpType.Notification;

        [Header("Notification Settings")]
        [SerializeField] private VisualTreeAsset notificationTemplate;
        [SerializeField] private float displayDuration   = 3f;
        [SerializeField] private float animationDuration = 0.5f;

        private VisualElement        _container;
        private Queue<VisualElement> _elementPool = new();

        private void Awake()
        {
            if(uiDocument == null) return;

            var root = uiDocument.rootVisualElement;
            _container = root.Q<VisualElement>("Con_Notification");

            Show();
        }

        public void TriggerNotification(NotificationType type, Team team)
        {
            if(_container == null || notificationTemplate == null) return;

            VisualElement notificationItem = GetFromPool();
            SetupNotificationItem(notificationItem, type, team);

            _container.Add(notificationItem);

            AnimateNotificationAsync(notificationItem).Forget();
        }

        private void SetupNotificationItem(VisualElement item, NotificationType type, Team team)
        {
            item.RemoveFromClassList("notification-red");
            item.RemoveFromClassList("notification-blue");

            string teamClass = team == Team.Red ? "notification-red" : "notification-blue";
            item.AddToClassList(teamClass);

            var label = item.Q<Label>("Txt_Message");
            if(label != null)
            {
                label.text = GetNotificationText(type, team);
            }
        }

        private string GetNotificationText(NotificationType type, Team team)
        {
            string teamName = team == Team.Red ? "Kırmızı Takım" : "Mavi Takım";
            return type switch
                   {
                       NotificationType.TowerDestroyed   => $"{teamName}'ın bir kulesi yıkıldı!",
                       NotificationType.GolemSpawned     => $"{teamName} sahaya Golem çağırdı!",
                       NotificationType.ResourceCaptured => $"{teamName} kaynak noktasını ele geçirdi!",
                       _                                 => $"{teamName} bir eylem gerçekleştirdi!"
                   };
        }

        private async UniTaskVoid AnimateNotificationAsync(VisualElement item)
        {
            item.style.scale     = new StyleScale(new Scale(Vector3.zero));
            item.style.opacity   = 0f;
            item.style.translate = new StyleTranslate(new Translate(0f, 30f, 0f));

            var enterSeq = Sequence.Create();
            enterSeq.Group(Tween.Custom(0f, 1f, animationDuration, onValueChange: val =>
                item.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))), ease: Ease.OutBack));

            enterSeq.Group(Tween.Custom(0f, 1f, animationDuration, onValueChange: val =>
                item.style.opacity = val, ease: Ease.OutQuad));

            enterSeq.Group(Tween.Custom(30f, 0f, animationDuration, onValueChange: val =>
                item.style.translate = new StyleTranslate(new Translate(0f, val, 0f)), ease: Ease.OutQuad));

            await enterSeq.ToYieldInstruction();

            await UniTask.WaitForSeconds(displayDuration);

            var exitSeq = Sequence.Create();
            exitSeq.Group(Tween.Custom(1f, 0f, animationDuration, onValueChange: val =>
                item.style.opacity = val, ease: Ease.InQuad));

            exitSeq.Group(Tween.Custom(0f, -50f, animationDuration, onValueChange: val =>
                item.style.translate = new StyleTranslate(new Translate(0f, val, 0f)), ease: Ease.InQuad));

            await exitSeq.ToYieldInstruction();

            item.RemoveFromHierarchy();
            _elementPool.Enqueue(item);
        }

        private VisualElement GetFromPool()
        {
            return _elementPool.Count > 0 ? _elementPool.Dequeue() : notificationTemplate.Instantiate();
        }
    }
}
