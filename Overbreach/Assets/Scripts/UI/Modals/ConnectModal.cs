using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class ConnectModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.ConnectRoom;

        private VisualElement _root;
        private TextField     _roomNameInput;
        private Toggle        _offlineModeToggle;
        private Button        _btnConfirm;
        private Button        _btnCancel;

        private UniTaskCompletionSource<(bool isConfirmed, string roomId, bool isOffline)> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _root              = root.Q<VisualElement>("Root");
            _roomNameInput     = root.Q<TextField>("Input_RoomID");
            _offlineModeToggle = root.Q<Toggle>("Toggle_OfflineMode");
            _btnConfirm        = root.Q<Button>("Btn_Connect");
            _btnCancel         = root.Q<Button>("Btn_Cancel");

            _btnConfirm.clicked += OnConfirmClicked;
            _btnCancel.clicked  += OnCancelClicked;

            Hide();
        }

        private void OnDestroy()
        {
            _btnConfirm.clicked -= OnConfirmClicked;
            _btnCancel.clicked  -= OnCancelClicked;
        }

        public async UniTask<(bool isConfirmed, string roomId, bool isOffline)> ShowAsync()
        {
            if(_roomNameInput != null) _roomNameInput.value         = "";
            if(_offlineModeToggle != null) _offlineModeToggle.value = true;

            Show();
            _tcs = new UniTaskCompletionSource<(bool, string, bool)>();
            return await _tcs.Task;
        }

        private void OnConfirmClicked()
        {
            string roomId    = _roomNameInput?.value ?? "";
            bool   isOffline = _offlineModeToggle?.value ?? false;

            _tcs?.TrySetResult((true, roomId, isOffline));
            Hide();
        }

        private void OnCancelClicked()
        {
            _tcs?.TrySetResult((false, "", false));
            Hide();
        }

        public override void Show()
        {
            if(_root != null) _root.style.display = DisplayStyle.Flex;
        }

        public override void Hide()
        {
            if(_root != null) _root.style.display = DisplayStyle.None;
        }
    }
}
