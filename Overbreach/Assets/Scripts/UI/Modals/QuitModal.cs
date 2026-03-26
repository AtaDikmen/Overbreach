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

        private Label  _titleLabel;
        private Button _btnQuitGame;
        private Button _btnQuitAccount;
        private Button _btnCancel;

        private UniTaskCompletionSource<QuitAction> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _titleLabel = root.Q<Label>("Txt_Title");

            _btnQuitGame    = root.Q<Button>("Btn_QuitGame");
            _btnQuitAccount = root.Q<Button>("Btn_QuitAccount");
            _btnCancel      = root.Q<Button>("Btn_Cancel");

            _btnQuitGame.clicked    += () => ResolveAction(QuitAction.QuitGame);
            _btnQuitAccount.clicked += () => ResolveAction(QuitAction.QuitAccount);
            _btnCancel.clicked      += () => ResolveAction(QuitAction.Cancel);

            base.Hide();
        }

        // --- Lokalization ---
        protected override async UniTaskVoid TranslateUIAsync()
        {
            _titleLabel.text     = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Quit");
            _btnQuitGame.text    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Quit_Game");
            _btnQuitAccount.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Quit_Account");
            _btnCancel.text      = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
        }

        public async UniTask<QuitAction> ShowAsync()
        {
            base.Show();
            _tcs = new UniTaskCompletionSource<QuitAction>();
            return await _tcs.Task;
        }

        private void ResolveAction(QuitAction action)
        {
            _tcs?.TrySetResult(action);
            base.Hide();
        }
    }
}
