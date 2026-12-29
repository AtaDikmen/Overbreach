using Cysharp.Threading.Tasks;
using Enums;
using Services.PlayFab;
using UI.Pages;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using UnityEngine.UIElements;

namespace UI
{
    public class LoginManager : MonoBehaviour
    {
        private UIManager          _uiManager;
        private LoginPage          _loginPage;
        private PlayFabAuthService _authService;

        private bool _isRegisterMode = false;

        [Inject]
        public void Construct(UIManager uiManager, PlayFabAuthService authService)
        {
            _uiManager   = uiManager;
            _authService = authService;
        }

        private void Start()
        {
            _loginPage = _uiManager.GetPage<LoginPage>(UIPageType.Login);
            _uiManager.OpenPage(UIPageType.Login);

            BindEvents();
            _loginPage.ToggleRegisterMode(_isRegisterMode);

            TryAutoLoginAsync().Forget();
        }

        private void OnDestroy() => UnbindEvents();

        private void BindEvents()
        {
            _loginPage.BtnLogin.clicked      += OnLoginClicked;
            _loginPage.BtnSignUp.clicked     += OnSignUpClicked;
            _loginPage.BtnToggleMode.clicked += OnToggleModeClicked;
            _loginPage.BtnSubmitName.clicked += OnSubmitNameClicked;
            foreach(var field in new[] { _loginPage.EmailInput, _loginPage.PasswordInput, _loginPage.UserNameInput })
                field.RegisterCallback<KeyDownEvent>(OnFieldKey, TrickleDown.TrickleDown);
        }

        private void UnbindEvents()
        {
            _loginPage.BtnLogin.clicked      -= OnLoginClicked;
            _loginPage.BtnSignUp.clicked     -= OnSignUpClicked;
            _loginPage.BtnToggleMode.clicked -= OnToggleModeClicked;
            _loginPage.BtnSubmitName.clicked -= OnSubmitNameClicked;
            foreach(var field in new[] { _loginPage.EmailInput, _loginPage.PasswordInput, _loginPage.UserNameInput })
                field.UnregisterCallback<KeyDownEvent>(OnFieldKey, TrickleDown.TrickleDown);
        }

        private void OnFieldKey(KeyDownEvent evt)
        {
            if(evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
            if(evt.currentTarget is not TextField field || !field.enabledInHierarchy) return;
            evt.StopPropagation();
            if(field == _loginPage.EmailInput) _loginPage.PasswordInput.Focus();
            else if(field == _loginPage.UserNameInput) OnSubmitNameClicked();
            else if(_isRegisterMode) OnSignUpClicked();
            else OnLoginClicked();
        }

        private async UniTaskVoid TryAutoLoginAsync()
        {
            SetInteractable(false);
            _loginPage.SetStatus("Authenticating");

            var result = await _authService.TryAutoLoginAsync();

            if(result.isSuccess)
            {
                HandleLoginSuccess(result.needsDisplayName);
            }
            else
            {
                _loginPage.SetError(result.errorMessage);
                SetInteractable(true);
            }
        }

        private async void OnLoginClicked()
        {
            string email    = _loginPage.EmailInput.value;
            string password = _loginPage.PasswordInput.value;

            if(string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                _loginPage.SetStatus("Error_Empty");
                return;
            }

            SetInteractable(false);
            _loginPage.SetStatus("Logging");

            var result = await _authService.LoginWithEmailAsync(email, password);

            if(result.isSuccess)
            {
                HandleLoginSuccess(result.needsDisplayName);
            }
            else
            {
                _loginPage.SetError(result.errorMessage);
                SetInteractable(true);
            }
        }

        private async void OnSignUpClicked()
        {
            string email    = _loginPage.EmailInput.value;
            string password = _loginPage.PasswordInput.value;

            if(string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                _loginPage.SetStatus("Error_FillAll");
                return;
            }

            SetInteractable(false);
            _loginPage.SetStatus("Creating_Account");

            var result = await _authService.RegisterAsync(email, password);

            if(result.isSuccess)
            {
                // Kayıt olan birinin ismi henüz yoktur, direkt isim ekranına al
                HandleLoginSuccess(needsDisplayName: true);
            }
            else
            {
                _loginPage.SetError(result.errorMessage);
                SetInteractable(true);
            }
        }

        private async void OnSubmitNameClicked()
        {
            string displayName = _loginPage.UserNameInput.value;

            if(string.IsNullOrEmpty(displayName) || displayName.Length < 3)
            {
                _loginPage.SetStatus("Error_InvalidName");
                return;
            }

            SetInteractable(false);
            _loginPage.SetStatus("Saving_Name");

            var result = await _authService.UpdateDisplayNameAsync(displayName);

            if(result.isSuccess)
            {
                GoToMainMenu();
            }
            else
            {
                _loginPage.SetError(result.errorMessage);
                SetInteractable(true);
            }
        }

        private void HandleLoginSuccess(bool needsDisplayName)
        {
            if(needsDisplayName)
            {
                _loginPage.SetError("");
                _loginPage.ShowDisplayNamePanel();
                SetInteractable(true);
            }
            else
            {
                GoToMainMenu();
            }
        }

        private void OnToggleModeClicked()
        {
            _isRegisterMode = !_isRegisterMode;
            _loginPage.ToggleRegisterMode(_isRegisterMode);
        }

        private void SetInteractable(bool state)
        {
            _loginPage.EmailInput.SetEnabled(state);
            _loginPage.PasswordInput.SetEnabled(state);
            _loginPage.BtnLogin.SetEnabled(state);
            _loginPage.BtnSignUp.SetEnabled(state);
            _loginPage.BtnToggleMode.SetEnabled(state);

            _loginPage.UserNameInput.SetEnabled(state);
            _loginPage.BtnSubmitName.SetEnabled(state);
        }

        private void GoToMainMenu()
        {
            // Sahneler arası asenkron yükleme (UniTask ile sarmalanabilir)
            SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}
