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

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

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

        public void SetError(string message)
        {
            if(_txtError == null) return;
            _txtError.text          = message;
            _txtError.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void ToggleRegisterMode(bool isRegistering)
        {
            SetError("");
            BtnLogin.style.display  = isRegistering ? DisplayStyle.None : DisplayStyle.Flex;
            BtnSignUp.style.display = isRegistering ? DisplayStyle.Flex : DisplayStyle.None;
            BtnToggleMode.text      = isRegistering ? "Zaten hesabın var mı? Giriş Yap" : "Hesabın yok mu? Kayıt Ol";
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
