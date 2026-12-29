using Character.Combat;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class ConnectModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.ConnectRoom;

        private        VisualElement                                                              _root;
        private        TextField                                                                  _room;
        private        Button                                                                     _connect;
        private        bool                                                                       _offline;
        private        string                                                                     _connectText = "Connect";
        private static bool                                                                       Tr => SkillReadout.Turkish;
        private        UniTaskCompletionSource<(bool isConfirmed, string roomId, bool isOffline)> _tcs;

        private void Awake()
        {
            var document = uiDocument.rootVisualElement;
            MenuLayout.BindDialog(document, TryCancel);
            _root                                      =  document.Q("Root");
            _root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            _room                                      =  _root.Q<TextField>("Input_RoomID");
            _connect                                   =  _root.Q<Button>("Btn_Connect");
            _root.Q<Button>("Online").clicked          += () => SetMode(false);
            _root.Q<Button>("Practice").clicked        += () => SetMode(true);
            _root.Q<Button>("Generate").clicked += () =>
            {
                _room.value = System.Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
                _room.Focus();
                _room.SelectAll();
            };
            _room.RegisterValueChangedCallback(_ =>
            {
                _root.Q<Label>("Notice").text = "";
                UpdateButton();
            });
            _room.RegisterCallback<KeyDownEvent>(evt =>
            {
                if(evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                evt.StopPropagation();
                Confirm();
            }, TrickleDown.TrickleDown);
            _connect.clicked                      += Confirm;
            _root.Q<Button>("Btn_Cancel").clicked += () => TryCancel();
            base.Hide();
        }

        private void UpdateButton() => _connect.SetEnabled(_offline || !string.IsNullOrWhiteSpace(_room.value));

        private void SetMode(bool offline)
        {
            _offline = offline;
            _root.Q("Online").EnableInClassList("selected", !offline);
            _root.Q("Practice").EnableInClassList("selected", offline);
            _root.Q("RoomEntry").style.display = offline ? DisplayStyle.None : DisplayStyle.Flex;
            _root.Q<Label>("Notice").text      = "";
            _root.Q<Label>("RoomHint").text = offline
                ? (Tr ? "Tek başına antrenman yap. Oda kimliği gerekmez." : "Practice solo without a room ID.")
                : (Tr ? "Arkadaşlarınla aynı odaya girmek için ortak bir kimlik kullan veya yeni bir kimlik üret." :
                    "Enter a shared room ID to join friends, or generate one and share it with them.");
            _root.Q<Label>("ConnectText").text = offline ? (Tr ? "Antrenman" : "Practice") : _connectText;
            UpdateButton();
        }

        protected override async UniTask TranslateUIAsync()
        {
            var menu = LocalizationTable.Menu;
            _root.Q<Label>("Lbl_Title").text   = await LocalizationService.GetLocalizedStringAsync(menu, "ConnectToRoom");
            _root.Q<Button>("Btn_Cancel").text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
            _room.label                        = await LocalizationService.GetLocalizedStringAsync(menu, "RoomID");
            _room.textEdition.placeholder      = await LocalizationService.GetLocalizedStringAsync(menu, "Input_RoomID");
            _connectText                       = await LocalizationService.GetLocalizedStringAsync(menu, "Connect");
            _root.Q<Button>("Online").text     = Tr ? "Çevrimiçi" : "Online";
            _root.Q<Button>("Practice").text   = Tr ? "Çevrimdışı" : "Offline";
            _root.Q<Button>("Generate").text   = Tr ? "Kimlik üret" : "Generate ID";
            SetMode(_offline);
        }

        public async UniTask<(bool isConfirmed, string roomId, bool isOffline)> ShowAsync(string notice = "")
        {
            if(_tcs != null) return (false, "", false);
            _tcs = new UniTaskCompletionSource<(bool, string, bool)>();
            _room.SetValueWithoutNotify("");
            SetMode(false);
            _root.Q<Label>("Notice").text = notice;
            base.Show();
            _room.Focus();
            return await _tcs.Task;
        }

        private void Confirm()
        {
            if(!_offline && string.IsNullOrWhiteSpace(_room.value)) return;
            Resolve(true, _offline ? "Practice" : _room.value.Trim());
        }

        public override bool TryCancel()
        {
            if(_tcs == null) return false;
            Resolve(false, "");
            return true;
        }

        private void Resolve(bool confirmed, string room)
        {
            var pending = _tcs;
            _tcs = null;
            base.Hide();
            pending?.TrySetResult((confirmed, room, confirmed && _offline));
        }
    }
}
