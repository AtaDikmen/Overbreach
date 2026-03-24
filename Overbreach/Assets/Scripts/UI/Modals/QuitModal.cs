using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public enum QuitAction
    {
        Cancel,
        QuitGame,
        QuitAccount
    }

    public class QuitModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.Quit;

        private VisualElement _root;
        private Label         _titleLabel;
        private Button        _btnQuitGame;
        private Button        _btnQuitAccount;
        private Button        _btnCancel;

        private UniTaskCompletionSource<QuitAction> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _root       = root.Q<VisualElement>("Root");
            _titleLabel = root.Q<Label>("Txt_Title");

            _btnQuitGame    = root.Q<Button>("Btn_QuitGame");
            _btnQuitAccount = root.Q<Button>("Btn_QuitAccount");
            _btnCancel      = root.Q<Button>("Btn_Cancel");

            _btnQuitGame.clicked    += () => ResolveAction(QuitAction.QuitGame);
            _btnQuitAccount.clicked += () => ResolveAction(QuitAction.QuitAccount);
            _btnCancel.clicked      += () => ResolveAction(QuitAction.Cancel);

            Hide();
        }

        public async UniTask<QuitAction> ShowAsync()
        {
            Show();
            _tcs = new UniTaskCompletionSource<QuitAction>();
            return await _tcs.Task;
        }

        private void ResolveAction(QuitAction action)
        {
            _tcs?.TrySetResult(action);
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
