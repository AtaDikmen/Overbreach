using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.UIElements;

namespace UI.Pages
{
    public class LoginPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Login;

        // Kapsayıcılar (Containers)
        private VisualElement _authContainer;
        private VisualElement _displayNameContainer;

        // Auth Elemanları
        public TextField EmailInput    { get; private set; }
        public TextField PasswordInput { get; private set; }
        public Button    BtnLogin      { get; private set; }
        public Button    BtnSignUp     { get; private set; }
        public Button    BtnToggleMode { get; private set; }

        // Display Name Elemanları
        public TextField UserNameInput { get; private set; }
        public Button    BtnSubmitName { get; private set; }

        private Label _txtError;

        private bool _isRegisteringMode;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;
            MenuLayout.Fit(root, "Board", 1200, 720);

            _authContainer        = root.Q<VisualElement>("Con_Auth");
            _displayNameContainer = root.Q<VisualElement>("Con_Username");

            EmailInput    = root.Q<TextField>("Input_Email");
            PasswordInput = root.Q<TextField>("Input_Password");

            UserNameInput = root.Q<TextField>("Input_Username");
            BtnSubmitName = root.Q<Button>("Btn_SubmitName");

            BtnLogin      = root.Q<Button>("Btn_Login");
            BtnSignUp     = root.Q<Button>("Btn_SignUp");
            BtnToggleMode = root.Q<Button>("Btn_ToggleMode");

            _txtError = root.Q<Label>("Txt_Error");

            SetError("");
            ShowAuthPanel(); // Başlangıçta Auth panelini göster
            base.Hide();
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            EmailInput.label    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Email");
            PasswordInput.label = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Password");
            UserNameInput.label = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Username");
            BtnSubmitName.text  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Submit");
            BtnLogin.text       = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Login");
            BtnSignUp.text      = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "SignUp");
            UpdateToggleModeTextAsync().Forget();
        }

        public void SetError(string message)
        {
            if(_txtError == null) return;
            _txtError.text          = message;
            _txtError.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void ToggleRegisterMode(bool isRegistering)
        {
            _isRegisteringMode = isRegistering;

            SetError("");
            BtnLogin.style.display  = isRegistering ? DisplayStyle.None : DisplayStyle.Flex;
            BtnSignUp.style.display = isRegistering ? DisplayStyle.Flex : DisplayStyle.None;

            UpdateToggleModeTextAsync().Forget();
        }

        private async UniTaskVoid UpdateToggleModeTextAsync()
        {
            if(BtnToggleMode == null) return;

            string key = _isRegisteringMode ? "Have_Account" : "No_Account";
            BtnToggleMode.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, key);
        }

        public void ShowAuthPanel()
        {
            _authContainer.style.display        = DisplayStyle.Flex;
            _displayNameContainer.style.display = DisplayStyle.None;
        }

        public void ShowDisplayNamePanel()
        {
            _authContainer.style.display        = DisplayStyle.None;
            _displayNameContainer.style.display = DisplayStyle.Flex;
        }
    }
}
