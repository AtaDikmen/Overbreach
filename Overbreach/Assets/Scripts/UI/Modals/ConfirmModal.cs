using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class ConfirmModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.Confirm;

        private VisualElement _root;
        private Label         _titleLabel;
        private Label         _messageLabel;
        private Button        _yesButton;
        private Button        _noButton;

        private UniTaskCompletionSource<bool> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            // UI Builder'da Modal'ın ana div'i
            _root         = root.Q<VisualElement>("Root");
            _titleLabel   = root.Q<Label>("ConfirmTitle");
            _messageLabel = root.Q<Label>("ConfirmMessage");
            _yesButton    = root.Q<Button>("Btn_Confirm");
            _noButton     = root.Q<Button>("Btn_Cancel");

            _yesButton.clicked += OnYesClicked;
            _noButton.clicked  += OnNoClicked;

            Hide(); // Başlangıçta gizli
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

            Show();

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
