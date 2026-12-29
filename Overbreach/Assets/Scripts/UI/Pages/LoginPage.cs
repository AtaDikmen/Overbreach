using Cysharp.Threading.Tasks;
using Enums;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization.Settings;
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
            _language         =  root.Q<Button>("Language");
            _language.clicked += ToggleLanguage;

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

        private          Button                     _language;
        private readonly Dictionary<string, string> _strings = new();
        private          string                     _status;
        private          int                        _translationVersion;

        private void ToggleLanguage()
        {
            var locales = LocalizationSettings.AvailableLocales.Locales;
            if(locales.Count < 2) return;
            int next = (locales.IndexOf(LocalizationSettings.SelectedLocale) + 1) % locales.Count;
            LocalizationService.ChangeLanguageAsync(next).Forget();
        }

        protected override async UniTask TranslateUIAsync()
        {
            int version = ++_translationVersion;
            foreach(string key in new[]
                                  {
                                      "Email", "Password", "Username", "Submit", "Login", "SignUp",
                                      "Have_Account", "No_Account", "Authenticating", "Creating_Account", "Logging",
                                      "Saving_Name", "Error_Empty", "Error_FillAll", "Error_InvalidName"
                                  })
            {
                string value = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, key);
                if(!this || version != _translationVersion) return;
                _strings[key] = value;
            }
            _language.text = LocalizationSettings.SelectedLocale.Identifier.Code.Split('-')[0].ToUpperInvariant();
            ApplyLabels();
        }

        private void ApplyLabels()
        {
            EmailInput.label              = _strings["Email"];
            PasswordInput.label           = _strings["Password"];
            UserNameInput.label           = _strings["Username"];
            BtnSubmitName.Q<Label>().text = _strings["Submit"];
            BtnLogin.Q<Label>().text      = _strings["Login"];
            BtnSignUp.Q<Label>().text     = _strings["SignUp"];
            BtnToggleMode.text            = _strings[_isRegisteringMode ? "Have_Account" : "No_Account"];
            if(_status != null) _txtError.text = _strings[_status];
        }

        public void SetError(string message)
        {
            _status               = null;
            _txtError.text        = message;
            _txtError.style.color = (Color)new Color32(255, 170, 147, 255);
        }

        public void SetStatus(string key)
        {
            _strings.TryGetValue(key, out string text);
            SetError(text);
            _status = key;
            if(!key.StartsWith("Error_")) _txtError.style.color = (Color)new Color32(128, 217, 216, 255);
        }

        public void ToggleRegisterMode(bool isRegistering)
        {
            _isRegisteringMode = isRegistering;
            SetError("");
            BtnLogin.style.display  = isRegistering ? DisplayStyle.None : DisplayStyle.Flex;
            BtnSignUp.style.display = isRegistering ? DisplayStyle.Flex : DisplayStyle.None;
            if(_strings.TryGetValue(isRegistering ? "Have_Account" : "No_Account", out string label))
                BtnToggleMode.text = label;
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
