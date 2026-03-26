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

        private string _currentVersion;
        private string _requiredVersion;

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

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _btnUpdate.clicked -= OnUpdateClicked;
            _btnQuit.clicked   -= OnQuitClicked;
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            if(_btnUpdate != null)
                _btnUpdate.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Update");

            if(_btnQuit != null)
                _btnQuit.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Quit");

            if(!string.IsNullOrEmpty(_currentVersion) && !string.IsNullOrEmpty(_requiredVersion) && _messageLabel != null)
                _messageLabel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "VersionCheck_Message", TextCase.AsIs, _currentVersion, _requiredVersion);
        }

        public async UniTask<VersionCheckAction> ShowAsync(string currentVersion, string requiredVersion)
        {
            _currentVersion  = currentVersion;
            _requiredVersion = requiredVersion;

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
