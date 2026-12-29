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
            MenuLayout.BindDialog(root, TryCancel);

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
        private int _translationVersion;

        protected override async UniTask TranslateUIAsync()
        {
            int version = ++_translationVersion;
            await UniTask.NextFrame();
            if(!this || version != _translationVersion) return;
            var menu    = LocalizationTable.Menu;
            var title   = await LocalizationService.GetLocalizedStringAsync(menu, "Quit");
            var game    = await LocalizationService.GetLocalizedStringAsync(menu, "Quit_Game");
            var account = await LocalizationService.GetLocalizedStringAsync(menu, "Quit_Account");
            var cancel  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
            if(!this || version != _translationVersion) return;
            _titleLabel.text                              = title;
            _btnQuitGame.Q<Label>("GameTitle").text       = game;
            _btnQuitAccount.Q<Label>("AccountTitle").text = account;
            _btnCancel.text                               = cancel;
            bool tr = Character.Combat.SkillReadout.Turkish;
            _btnQuitGame.Q<Label>("GameDetail").text       = tr ? "Overbreach kapanır." : "Close Overbreach.";
            _btnQuitAccount.Q<Label>("AccountDetail").text = tr ? "Giriş ekranına dönersin." : "Return to the sign-in screen.";
        }

        public override bool TryCancel()
        {
            if(_tcs == null) return false;
            ResolveAction(QuitAction.Cancel);
            return true;
        }

        public async UniTask<QuitAction> ShowAsync()
        {
            if(_tcs != null) return QuitAction.Cancel;
            _tcs = new UniTaskCompletionSource<QuitAction>();
            base.Show();
            _btnCancel.Focus();
            return await _tcs.Task;
        }

        private void ResolveAction(QuitAction action)
        {
            var pending = _tcs;
            _tcs = null;
            base.Hide();
            pending?.TrySetResult(action);
        }
    }
}
