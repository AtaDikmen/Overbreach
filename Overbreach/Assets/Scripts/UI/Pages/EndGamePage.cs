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

        private VisualElement _pageContainer;
        private Label         _resultText;
        private VisualElement _background; // Rengini değiştirmek için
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

            _pageContainer    = root.Q<VisualElement>("Pnl_GameEnd");
            _resultText       = root.Q<Label>("Txt_ResultTitle");
            _background       = root.Q<VisualElement>("Img_EndBackground");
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
                _resultText.text                  = "VICTORY";
                _resultText.style.color           = new StyleColor(Color.yellow);
                _background.style.backgroundColor = new StyleColor(new Color(0, 0, 0.5f, 0.8f)); // Mavi transparan
            }
            else
            {
                _resultText.text                  = "DEFEAT";
                _resultText.style.color           = new StyleColor(Color.red);
                _background.style.backgroundColor = new StyleColor(new Color(0.5f, 0, 0, 0.8f)); // Kırmızı transparan
            }

            Show();
        }

        private void ReturnToMainMenu()
        {
            if(_realtime != null && _realtime.connected)
                _realtime.Disconnect();

            SceneManager.LoadSceneAsync("MainMenu");
        }

        public override void Show() => _pageContainer.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageContainer.style.display = DisplayStyle.None;
    }
}
