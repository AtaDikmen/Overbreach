using System;
using Cysharp.Threading.Tasks;
using Enums;
using UI.Modals;
using UI.Pages;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using Services.PlayFab;
using Core.Managers;

namespace UI
{
    public class MainMenuManager : MonoBehaviour
    {
        internal static bool   HandoffFailed;
        internal static string RetryRoom;

        private async UniTaskVoid RetryConnection(string room)
        {
            await UniTask.NextFrame(cancellationToken: destroyCancellationToken);
            _mainMenuPage.ExecuteConnection(room, false, true);
        }
        private UIManager               _uiManager;
        private LobbyPage               _lobby;
        private MainMenuPage            _mainMenuPage;
        private PlayFabAuthService      _authService;
        private PlayFabTitleDataService _titleDataService;
        private PlayFabFeedbackService  _feedbackService;

        private UserDataManager _userDataManager;

        [Inject]
        public void Construct(UIManager uiManager, PlayFabAuthService authService, PlayFabTitleDataService titleDataService, PlayFabFeedbackService feedbackService, UserDataManager userDataManager)
        {
            _uiManager        = uiManager;
            _authService      = authService;
            _titleDataService = titleDataService;
            _feedbackService  = feedbackService;
            _userDataManager  = userDataManager;
        }

        private void Start()
        {
            _mainMenuPage = _uiManager.GetPage<MainMenuPage>(UIPageType.MainMenu);

            _lobby          =  _uiManager.GetPage<LobbyPage>(UIPageType.Lobby);
            _lobby.Rejected += ShowConnection;
            _uiManager.OpenPage(UIPageType.MainMenu);

            _mainMenuPage.ConnectionFailed          += ShowConnection;
            _mainMenuPage.OnConnectButtonClicked    += OpenConnectModal;
            _mainMenuPage.OnLoadoutButtonClicked    += GoToLoadout;
            _mainMenuPage.OnLobbyJoinRequested      += GoToLobby;
            _mainMenuPage.OnSettingsButtonClicked   += GoToSettings;
            _mainMenuPage.OnLogoutButtonClicked     += HandleLogoutSequence;
            _mainMenuPage.OnSuggestionButtonClicked += HandleSuggestionSequence;
            _mainMenuPage.OnGuideButtonClicked      += OpenGuide;
            _mainMenuPage.OnProfileButtonClicked    += OpenProfilePage;

            if(RetryRoom != null)
            {
                string room = RetryRoom;
                RetryRoom = null;
                RetryConnection(room).Forget();
            }
            else if(HandoffFailed)
            {
                HandoffFailed = false;
                if(ReturnTicket.Available) _mainMenuPage.ReturnFailed();
                else
                    ShowConnection(Character.Combat.SkillReadout.Turkish
                        ? "Maç bağlantısı yeniden kurulamadı." : "Could not restore the match connection.");
            }
            CheckVersionRequirementsAsync().Forget();
            _userDataManager.InitializeAsync().Forget();
        }

        private void OnDestroy()
        {
            if(_lobby) _lobby.Rejected -= ShowConnection;
            if(_mainMenuPage != null)
            {
                _mainMenuPage.ConnectionFailed          -= ShowConnection;
                _mainMenuPage.OnConnectButtonClicked    -= OpenConnectModal;
                _mainMenuPage.OnLoadoutButtonClicked    -= GoToLoadout;
                _mainMenuPage.OnLobbyJoinRequested      -= GoToLobby;
                _mainMenuPage.OnSettingsButtonClicked   -= GoToSettings;
                _mainMenuPage.OnLogoutButtonClicked     -= HandleLogoutSequence;
                _mainMenuPage.OnSuggestionButtonClicked -= HandleSuggestionSequence;
                _mainMenuPage.OnGuideButtonClicked      -= OpenGuide;
                _mainMenuPage.OnProfileButtonClicked    -= OpenProfilePage;
            }
        }

        private void OpenGuide() => _uiManager.OpenPage(UIPageType.FieldGuide);

        private void OpenProfilePage()
        {
            _uiManager.OpenPage(UIPageType.UserProfile);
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

        private void OpenConnectModal() => ShowConnection("");
        public async void ShowConnection(string notice)
        {
            var connectModal = _uiManager.GetModal<ConnectModal>(UIModalType.ConnectRoom);

            if(connectModal != null)
            {
                var result = await connectModal.ShowAsync(notice);

                if(result.isConfirmed && !string.IsNullOrEmpty(result.roomId))
                    _mainMenuPage.ExecuteConnection(result.roomId, result.isOffline);
            }
        }

        private void HandleSuggestionSequence()
        {
            var modal = _uiManager.GetModal<SuggestionModal>(UIModalType.Suggestion);
            if(modal) modal.Open(SendFeedback);
        }

        private async UniTask<bool> SendFeedback(string text)
        {
            var response = await _feedbackService.SendFeedbackAsync(text);
            return response.isSuccess;
        }

        private void GoToLoadout()
        {
            _uiManager.OpenPage(UIPageType.Loadout);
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
                        ReturnTicket.Clear();
                        Debug.Log("<color=yellow>[MainMenuManager]</color> Hesaptan çıkılıyor...");
                        _userDataManager.ResetSession();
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
