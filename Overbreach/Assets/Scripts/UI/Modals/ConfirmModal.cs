using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class ConfirmModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.Confirm;

        private Label         _titleLabel;
        private Label         _messageLabel;
        private Button        _yesButton;
        private Button        _noButton;

        private UniTaskCompletionSource<bool> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _titleLabel   = root.Q<Label>("ConfirmTitle");
            _messageLabel = root.Q<Label>("ConfirmMessage");
            _yesButton    = root.Q<Button>("Btn_Confirm");
            _noButton     = root.Q<Button>("Btn_Cancel");

            _yesButton.clicked += OnYesClicked;
            _noButton.clicked  += OnNoClicked;

            base.Hide();
        }

        private void OnDestroy()
        {
            _yesButton.clicked -= OnYesClicked;
            _noButton.clicked  -= OnNoClicked;
        }

        public async UniTask<bool> ShowAsync(string title, string message)
        {
            if(_titleLabel != null) _titleLabel.text     = title;
            if(_messageLabel != null) _messageLabel.text = message;

            base.Show();

            _tcs = new UniTaskCompletionSource<bool>();
            return await _tcs.Task;
        }

        private void OnYesClicked()
        {
            _tcs?.TrySetResult(true);
            Hide();
        }

        private void OnNoClicked()
        {
            _tcs?.TrySetResult(false);
            Hide();
        }
    }
}
