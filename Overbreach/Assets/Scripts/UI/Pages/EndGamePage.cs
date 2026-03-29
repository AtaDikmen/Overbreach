using Cysharp.Threading.Tasks;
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
        private Label         _victoryText;
        private Label         _defeatText;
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
            _victoryText      = root.Q<Label>("Txt_Victory");
            _defeatText       = root.Q<Label>("Txt_Lose");
            _returnMenuButton = root.Q<Button>("Btn_ReturnMenu");

            if(_returnMenuButton != null)
                _returnMenuButton.clicked += OnReturnToMainMenuClicked;

            Hide();
        }


        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            _victoryText.text      = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Victory", TextCase.Upper);
            _defeatText.text       = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Defeat", TextCase.Upper);
            _returnMenuButton.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "ReturnMenu");
        }

        public void ShowResult(Team winningTeam, Team playerTeam)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            if(winningTeam == playerTeam)
            {
                _defeatText.style.display  = DisplayStyle.None;
                _victoryText.style.display = DisplayStyle.Flex;
            }
            else
            {
                _defeatText.style.display  = DisplayStyle.Flex;
                _victoryText.style.display = DisplayStyle.None;
            }

            Show();
        }

        // Click eventini doğrudan asenkron metoda bağlamamak (Fire and Forget) için aracı metot
        private void OnReturnToMainMenuClicked() => ReturnToMainMenuAsync().Forget();

        private async UniTaskVoid ReturnToMainMenuAsync()
        {
            _returnMenuButton.SetEnabled(false);

            if(_realtime != null && _realtime.connected)
            {
                _realtime.Disconnect();
                await UniTask.WaitUntil(() => _realtime.disconnected);
            }

            await SceneManager.LoadSceneAsync("MainMenu").ToUniTask();
        }

        public override void Show() => _pageRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageRoot.style.display = DisplayStyle.None;
    }
}
