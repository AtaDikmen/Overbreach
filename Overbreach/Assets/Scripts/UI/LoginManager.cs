using Cysharp.Threading.Tasks;
using Enums;
using Services.PlayFab;
using UI.Pages;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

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
        }

        private void UnbindEvents()
        {
            _loginPage.BtnLogin.clicked      -= OnLoginClicked;
            _loginPage.BtnSignUp.clicked     -= OnSignUpClicked;
            _loginPage.BtnToggleMode.clicked -= OnToggleModeClicked;
            _loginPage.BtnSubmitName.clicked -= OnSubmitNameClicked;
        }

        private async UniTaskVoid TryAutoLoginAsync()
        {
            SetInteractable(false);
            _loginPage.SetError("Oturum açılıyor...");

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
                _loginPage.SetError("E-posta ve şifre boş bırakılamaz.");
                return;
            }

            SetInteractable(false);
            _loginPage.SetError("Giriş yapılıyor...");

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
                _loginPage.SetError("Tüm alanları doldurmanız gerekmektedir.");
                return;
            }

            SetInteractable(false);
            _loginPage.SetError("Hesap oluşturuluyor...");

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
                _loginPage.SetError("Geçerli bir kullanıcı adı giriniz (Min 3 karakter).");
                return;
            }

            SetInteractable(false);
            _loginPage.SetError("İsim kaydediliyor...");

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
