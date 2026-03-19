using Enums;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;

namespace UI.Pages
{
    public class EndGamePage : UIPage
    {
        public override UIPageType PageType => UIPageType.EndGame;

        private VisualElement _pageRoot;
        private Label         _winText;
        private Label         _loseText;
        private Button        _returnMenuButton;

        private Realtime _realtime;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageRoot         = root.Q<VisualElement>("Root");
            _winText          = root.Q<Label>("Txt_Victory");
            _loseText         = root.Q<Label>("Txt_Lose");
            _returnMenuButton = root.Q<Button>("Btn_ReturnMenu");

            if(_returnMenuButton != null)
                _returnMenuButton.clicked += ReturnToMainMenu;

            Hide();
        }

        public void ShowResult(Team winningTeam, Team playerTeam)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            if(winningTeam == playerTeam)
            {
                _loseText.SetEnabled(false);
                _winText.SetEnabled(true);
            }
            else
            {
                _loseText.SetEnabled(true);
                _winText.SetEnabled(false);
            }

            Show();
        }

        private void ReturnToMainMenu()
        {
            if(_realtime != null && _realtime.connected)
                _realtime.Disconnect();

            SceneManager.LoadSceneAsync("MainMenu");
        }

        public override void Show() => _pageRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageRoot.style.display = DisplayStyle.None;
    }
}
