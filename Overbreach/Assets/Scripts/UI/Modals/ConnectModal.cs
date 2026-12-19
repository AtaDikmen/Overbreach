using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class ConnectModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.ConnectRoom;

        private Label     _title;
        private TextField _roomNameInput;
        private Toggle    _offlineModeToggle;
        private Button    _btnConnect;
        private Button    _btnCancel;

        private UniTaskCompletionSource<(bool isConfirmed, string roomId, bool isOffline)> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;
            MenuLayout.Fit(root, "ModalContainer", 1050, 680);

            _title             = root.Q<Label>("Lbl_Title");
            _roomNameInput     = root.Q<TextField>("Input_RoomID");
            _offlineModeToggle = root.Q<Toggle>("Toggle_OfflineMode");
            _btnConnect        = root.Q<Button>("Btn_Connect");
            _btnCancel         = root.Q<Button>("Btn_Cancel");

            _btnConnect.clicked += OnConnectClicked;
            _btnCancel.clicked  += OnCancelClicked;

            base.Hide();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _btnConnect.clicked -= OnConnectClicked;
            _btnCancel.clicked  -= OnCancelClicked;
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            _title.text              = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "ConnectToRoom");
            _btnCancel.text          = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
            _roomNameInput.label     = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "RoomID");
            _offlineModeToggle.label = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "OfflineTest");
            _btnConnect.text         = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Connect");
        }

        public async UniTask<(bool isConfirmed, string roomId, bool isOffline)> ShowAsync()
        {
            if(_roomNameInput != null) _roomNameInput.value         = "";
            if(_offlineModeToggle != null) _offlineModeToggle.value = true;

            base.Show();

            _tcs = new UniTaskCompletionSource<(bool, string, bool)>();
            return await _tcs.Task;
        }

        private void OnConnectClicked()
        {
            string roomId    = _roomNameInput?.value ?? "";
            bool   isOffline = _offlineModeToggle?.value ?? false;

            _tcs?.TrySetResult((true, roomId, isOffline));
            base.Hide();
        }

        private void OnCancelClicked()
        {
            _tcs?.TrySetResult((false, "", false));
            base.Hide();
        }
    }
}
