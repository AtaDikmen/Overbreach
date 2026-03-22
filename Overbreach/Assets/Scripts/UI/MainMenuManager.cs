using Enums;
using UI.Modals;
using UI.Pages;
using UnityEngine;
using VContainer;

namespace UI
{
    public class MainMenuManager : MonoBehaviour
    {
        private UIManager    _uiManager;
        private MainMenuPage _mainMenuPage;

        [Inject]
        public void Construct(UIManager uiManager, MainMenuPage mainMenuPage)
        {
            _uiManager    = uiManager;
            _mainMenuPage = mainMenuPage;
        }

        private void Start()
        {
            _uiManager.OpenPage(UIPageType.MainMenu);

            _mainMenuPage.OnLobbyJoinRequested    += GoToLobby;
            _mainMenuPage.OnSettingsButtonClicked += GoToSettings;
            _mainMenuPage.OnQuitButtonClicked     += HandleQuitSequence;
        }

        private void OnDestroy()
        {
            if(_mainMenuPage != null)
            {
                _mainMenuPage.OnLobbyJoinRequested    -= GoToLobby;
                _mainMenuPage.OnSettingsButtonClicked -= GoToSettings;
                _mainMenuPage.OnQuitButtonClicked     -= HandleQuitSequence;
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

        private async void HandleQuitSequence()
        {
            var confirmModal = _uiManager.GetModal<ConfirmModal>(UIModalType.Confirm);

            if(confirmModal != null)
            {
                bool isConfirmed = await confirmModal.ShowAsync("Oyundan Çık", "Masaüstüne dönmek istediğinize emin misiniz?");
                if(isConfirmed)
                {
                    Debug.Log("<color=red>[MainMenuController]</color> Oyundan çıkılıyor...");

#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }
            }
        }
    }
}
