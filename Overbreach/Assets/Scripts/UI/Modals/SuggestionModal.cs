using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class SuggestionModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.Suggestion;

        private Label     _titleLabel;
        private TextField _suggestionInput;
        private Button    _btnSubmit;
        private Button    _btnCancel;

        private UniTaskCompletionSource<(bool isSubmitted, string suggestionText)> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;
            MenuLayout.Fit(root, "ModalContainer", 1200, 700);

            _titleLabel      = root.Q<Label>("Lbl_Title");
            _suggestionInput = root.Q<TextField>("Input_Suggestion");
            _btnSubmit       = root.Q<Button>("Btn_Submit");
            _btnCancel       = root.Q<Button>("Btn_Cancel");

            _suggestionInput.RegisterValueChangedCallback(e =>
                _btnSubmit.SetEnabled(!string.IsNullOrWhiteSpace(e.newValue)));
            _btnSubmit.clicked += OnSubmitClicked;
            _btnCancel.clicked += OnCancelClicked;

            base.Hide();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_btnSubmit != null) _btnSubmit.clicked -= OnSubmitClicked;
            if(_btnCancel != null) _btnCancel.clicked -= OnCancelClicked;
        }

        // --- Lokalization ---
        private int _translationVersion;

        protected override async UniTask TranslateUIAsync()
        {
            int version = ++_translationVersion;
            await UniTask.NextFrame();
            if (!this || version != _translationVersion) return;
            var title = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Suggestion_Title");
            if (!this || version != _translationVersion) return;
            _titleLabel.text = title;

            if(_btnSubmit != null)
                _btnSubmit.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Submit");

            if(_btnCancel != null)
                _btnCancel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
        }

        public async UniTask<(bool isSubmitted, string suggestionText)> ShowAsync()
        {
            if(_suggestionInput != null)
                _suggestionInput.value = string.Empty; // Her açılışta içini temizle

            _btnSubmit.SetEnabled(false);
            base.Show();
            _suggestionInput.Focus();

            _tcs = new UniTaskCompletionSource<(bool, string)>();
            return await _tcs.Task;
        }

        private void OnSubmitClicked()
        {
            string text = _suggestionInput?.value ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return;
            _tcs?.TrySetResult((true, text.Trim()));
            base.Hide();
        }

        private void OnCancelClicked()
        {
            _tcs?.TrySetResult((false, string.Empty));
            base.Hide();
        }
    }
}
