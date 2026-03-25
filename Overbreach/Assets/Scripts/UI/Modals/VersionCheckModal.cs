using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public enum VersionCheckAction
    {
        Update,
        Quit
    }

    public class VersionCheckModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.VersionCheck;

        private Label  _messageLabel;
        private Button _btnUpdate;
        private Button _btnQuit;

        private UniTaskCompletionSource<VersionCheckAction> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _messageLabel = root.Q<Label>("Txt_Message");
            _btnUpdate    = root.Q<Button>("Btn_Update");
            _btnQuit      = root.Q<Button>("Btn_Quit");

            _btnUpdate.clicked += OnUpdateClicked;
            _btnQuit.clicked   += OnQuitClicked;

            base.Hide();
        }

        private void OnDestroy()
        {
            _btnUpdate.clicked -= OnUpdateClicked;
            _btnQuit.clicked   -= OnQuitClicked;
        }

        public async UniTask<VersionCheckAction> ShowAsync(string message)
        {
            if(_messageLabel != null) _messageLabel.text = message;

            base.Show();

            _tcs = new UniTaskCompletionSource<VersionCheckAction>();
            return await _tcs.Task;
        }

        private void OnUpdateClicked()
        {
            _tcs?.TrySetResult(VersionCheckAction.Update);
        }

        private void OnQuitClicked()
        {
            _tcs?.TrySetResult(VersionCheckAction.Quit);
        }
    }
}
