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

            // Base Show()'u çağırmıyoruz, çünkü notificationlar tetiklendikçe çalışır.
        }

        internal void ShowPresence(string player, Team team, bool returned)
        {
            if(_container == null || !notificationTemplate) return;
            bool tr = Character.Combat.SkillReadout.Turkish;
            string message = returned
                ? (tr ? $"{player} maça döndü." : $"{player} rejoined the match.")
                : (tr ? $"{player} ayrıldı. Bot devraldı." : $"{player} left. A bot took over.");
            var item = GetFromPool();
            SetupNotificationItem(item, message, team, false);
            _container.Add(item);
            AnimateNotificationAsync(item).Forget();
        }

        public void TriggerNotification(NotificationType type, Team team)
        {
            if(_container == null || notificationTemplate == null) return;

            // Çeviri ve animasyon işlemini fire-and-forget UniTaskVoid ile başlatıyoruz
            ProcessAndShowNotificationAsync(type, team).Forget();
        }

        private async UniTaskVoid ProcessAndShowNotificationAsync(NotificationType type, Team team)
        {
            VisualElement notificationItem = GetFromPool();

            // 1. Önce lokalizasyon metinlerini asenkron çöz
            string teamKey  = team == Team.Red ? "RedTeam" : "BlueTeam";
            string teamName = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, teamKey);

            // Unity Localization Smart String ile {0} parametresine takım adını yolluyoruz.
            // Örn: "{0} sahaya Golem çağırdı!" -> "Kırmızı Takım sahaya Golem çağırdı!"
            string localizedMessage = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Notification, type.ToString(), TextCase.AsIs, teamName);

            // 2. UI'ı Hazırla
            SetupNotificationItem(notificationItem, localizedMessage, team);
            _container.Add(notificationItem);

            // 3. Animasyonu Oynat
            await AnimateNotificationAsync(notificationItem);
        }

        private void SetupNotificationItem(VisualElement item, string message, Team team, bool richText = true)
        {
            item.RemoveFromClassList("notification-red");
            item.RemoveFromClassList("notification-blue");

            string teamClass = team == Team.Red ? "notification-red" : "notification-blue";
            item.AddToClassList(teamClass);

            var label = item.Q<Label>("Txt_Message");
            if(label != null)
            {
                label.enableRichText = richText;
                label.text           = message;
            }
        }

        private async UniTask AnimateNotificationAsync(VisualElement item)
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
