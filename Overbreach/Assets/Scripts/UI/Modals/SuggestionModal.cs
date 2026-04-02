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

        protected override void Start()
        {
            base.Start();

            var root = uiDocument.rootVisualElement;

            _titleLabel      = root.Q<Label>("Lbl_Title");
            _suggestionInput = root.Q<TextField>("Input_Suggestion");
            _btnSubmit       = root.Q<Button>("Btn_Submit");
            _btnCancel       = root.Q<Button>("Btn_Cancel");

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
        protected override async UniTask TranslateUIAsync()
        {
            if(_titleLabel != null)
                _titleLabel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Suggestion_Title");

            if(_btnSubmit != null)
                _btnSubmit.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Submit");

            if(_btnCancel != null)
                _btnCancel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
        }

        public async UniTask<(bool isSubmitted, string suggestionText)> ShowAsync()
        {
            if(_suggestionInput != null)
                _suggestionInput.value = string.Empty; // Her açılışta içini temizle

            base.Show();

            _tcs = new UniTaskCompletionSource<(bool, string)>();
            return await _tcs.Task;
        }

        private void OnSubmitClicked()
        {
            string text = _suggestionInput?.value ?? string.Empty;
            _tcs?.TrySetResult((true, text));
            base.Hide();
        }

        private void OnCancelClicked()
        {
            _tcs?.TrySetResult((false, string.Empty));
            base.Hide();
        }
    }
}
