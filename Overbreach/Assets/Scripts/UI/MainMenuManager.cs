using System;
using Cysharp.Threading.Tasks;
using Enums;
using UI.Modals;
using UI.Pages;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using Services.PlayFab;

namespace UI
{
    public class MainMenuManager : MonoBehaviour
    {
        private UIManager               _uiManager;
        private MainMenuPage            _mainMenuPage;
        private PlayFabAuthService      _authService;
        private PlayFabTitleDataService _titleDataService;
        private PlayFabFeedbackService  _feedbackService; 

        [Inject]
        public void Construct(UIManager uiManager, PlayFabAuthService authService, PlayFabTitleDataService titleDataService, PlayFabFeedbackService feedbackService)
        {
            _uiManager        = uiManager;
            _authService      = authService;
            _titleDataService = titleDataService;
            _feedbackService  = feedbackService;
        }

        private void Start()
        {
            _mainMenuPage = _uiManager.GetPage<MainMenuPage>(UIPageType.MainMenu);

            _uiManager.OpenPage(UIPageType.MainMenu);

            _mainMenuPage.OnConnectButtonClicked    += OpenConnectModal;
            _mainMenuPage.OnLobbyJoinRequested      += GoToLobby;
            _mainMenuPage.OnSettingsButtonClicked   += GoToSettings;
            _mainMenuPage.OnLogoutButtonClicked     += HandleLogoutSequence;
            _mainMenuPage.OnSuggestionButtonClicked += HandleSuggestionSequence; 

            CheckVersionRequirementsAsync().Forget();
        }

        private void OnDestroy()
        {
            if(_mainMenuPage != null)
            {
                _mainMenuPage.OnConnectButtonClicked    -= OpenConnectModal;
                _mainMenuPage.OnLobbyJoinRequested      -= GoToLobby;
                _mainMenuPage.OnSettingsButtonClicked   -= GoToSettings;
                _mainMenuPage.OnLogoutButtonClicked     -= HandleLogoutSequence;
                _mainMenuPage.OnSuggestionButtonClicked -= HandleSuggestionSequence;
            }
        }

        private async UniTaskVoid CheckVersionRequirementsAsync()
        {
            var result = await _titleDataService.GetVersionDataAsync();

            if(result.isSuccess && !string.IsNullOrEmpty(result.minRequiredVersion))
            {
                if(Version.TryParse(Application.version, out var currentVersion) && Version.TryParse(result.minRequiredVersion, out var requiredVersion))
                {
                    if(currentVersion < requiredVersion)
                    {
                        Debug.LogWarning($"<color=orange>[VersionCheck]</color> Sürüm Eski! Mevcut: {currentVersion}, İstenen: {requiredVersion}");
                        BlockMainMenuForUpdate(result.updateUrl, requiredVersion.ToString());
                    }
                }
            }
        }

        private async void BlockMainMenuForUpdate(string updateUrl, string requiredVersionStr)
        {
            var versionModal = _uiManager.GetModal<VersionCheckModal>(UIModalType.VersionCheck);

            if(versionModal != null)
            {
                var selectedAction = await versionModal.ShowAsync(Application.version, requiredVersionStr);

                if(selectedAction == VersionCheckAction.Update)
                {
                    if(!string.IsNullOrEmpty(updateUrl))
                        Application.OpenURL(updateUrl);

                    BlockMainMenuForUpdate(updateUrl, requiredVersionStr);
                }
                else if(selectedAction == VersionCheckAction.Quit)
                {
                    Debug.Log("<color=red>[MainMenuManager]</color> Eski sürüm nedeniyle oyundan çıkılıyor...");
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }
            }
        }

        private async void OpenConnectModal()
        {
            var connectModal = _uiManager.GetModal<ConnectModal>(UIModalType.ConnectRoom);

            if(connectModal != null)
            {
                var result = await connectModal.ShowAsync();

                if(result.isConfirmed && !string.IsNullOrEmpty(result.roomId))
                    _mainMenuPage.ExecuteConnection(result.roomId, result.isOffline);
            }
        }

        private async void HandleSuggestionSequence()
        {
            var suggestionModal = _uiManager.GetModal<SuggestionModal>(UIModalType.Suggestion);

            if(suggestionModal != null)
            {
                var result = await suggestionModal.ShowAsync();

                // Kullanıcı gönder butonuna bastıysa ve metin boş değilse PlayFab'e gönder
                if(result.isSubmitted && !string.IsNullOrWhiteSpace(result.suggestionText))
                {
                    var response = await _feedbackService.SendFeedbackAsync(result.suggestionText);

                    if(response.isSuccess)
                    {
                        Debug.Log("<color=green>[PlayFab]</color> Öneri başarıyla gönderildi!");
                        // Burada ileride istersen "Gönderildi" yazan bir PopUp çağırabilirsin.
                    }
                    else
                    {
                        Debug.LogError($"<color=red>[PlayFab]</color> Öneri gönderilemedi: {response.errorMessage}");
                    }
                }
            }
        }

        private void GoToLobby()
        {
            _uiManager.OpenPage(UIPageType.Lobby);
        }

        private void GoToSettings()
        {
            _uiManager.OpenPage(UIPageType.Settings);
        }

        private async void HandleLogoutSequence()
        {
            var quitModal = _uiManager.GetModal<QuitModal>(UIModalType.Quit);

            if(quitModal != null)
            {
                QuitAction selectedAction = await quitModal.ShowAsync();

                switch(selectedAction)
                {
                    case QuitAction.QuitGame:
                        Debug.Log("<color=red>[MainMenuManager]</color> Oyundan çıkılıyor...");
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.isPlaying = false;
#else
                        Application.Quit();
#endif
                        break;

                    case QuitAction.QuitAccount:
                        Debug.Log("<color=yellow>[MainMenuManager]</color> Hesaptan çıkılıyor...");
                        _authService.Logout();
                        SceneManager.LoadSceneAsync("Login");
                        break;

                    case QuitAction.Cancel:
                        break;
                }
            }
        }
    }
}
