using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class EndGamePage : UIPage
    {
        public override UIPageType PageType => UIPageType.EndGame;

        private VisualElement _pageRoot;

        private Label         _lblResultTitle;
        private VisualElement _imgClassIcon;
        private Label         _lblPlayerName;

        private Label _lblKDA;
        private Label _lblInGameLvl;
        private Label _lblTeamGold;

        private Button   _btnReturnMenu;
        private Realtime _realtime;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageRoot = root.Q<VisualElement>("Root");

            _lblResultTitle = root.Q<Label>("Lbl_ResultTitle");
            _imgClassIcon   = root.Q<VisualElement>("Img_ClassIcon");
            _lblPlayerName  = root.Q<Label>("Lbl_PlayerName");

            _lblKDA       = root.Q<Label>("Lbl_KDA");
            _lblInGameLvl = root.Q<Label>("Lbl_InGameLvl");
            _lblTeamGold  = root.Q<Label>("Lbl_TeamGold");

            _btnReturnMenu = root.Q<Button>("Btn_ReturnMenu");

            _btnReturnMenu.clicked += OnReturnToMainMenuClicked;

            Hide();
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            _btnReturnMenu.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "ReturnMenu");
        }

        /// <summary>
        /// GameManager üzerinden çağrılır.
        /// </summary>
        public void ShowResult(
            Team   winningTeam, Team   playerTeam,
            string playerName,  Sprite classSprite,
            int    kills,       int    deaths, int assists,
            int    inGameLevel, int    teamGold)
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible   = true;

            bool isVictory = (winningTeam == playerTeam);

            _pageRoot.EnableInClassList("defeat", !isVictory);

            _lblPlayerName.text = playerName;
            if(classSprite != null)
                _imgClassIcon.style.backgroundImage = new StyleBackground(classSprite);

            Show();

            LoadLocalizedDataAsync(isVictory, kills, deaths, assists, inGameLevel, teamGold).Forget();
        }

        private async UniTaskVoid LoadLocalizedDataAsync(bool isVictory, int kills, int deaths, int assists, int inGameLevel, int teamGold)
        {
            string titleKey = isVictory ? "Victory" : "Defeat";
            _lblResultTitle.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, titleKey, TextCase.Upper);
            _lblKDA.text         = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_KDA", TextCase.AsIs, kills, deaths, assists);
            _lblInGameLvl.text   = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_InGameLevel", TextCase.AsIs, inGameLevel);
            _lblTeamGold.text    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_TeamGold", TextCase.AsIs, teamGold);
        }

        private void OnReturnToMainMenuClicked() => ReturnToMainMenuAsync().Forget();

        private async UniTaskVoid ReturnToMainMenuAsync()
        {
            _btnReturnMenu.SetEnabled(false);

            if(_realtime != null && _realtime.connected)
            {
                _realtime.Disconnect();
                float deadline = Time.unscaledTime + 5f;
                await UniTask.WaitUntil(() => _realtime.disconnected || Time.unscaledTime >= deadline,
                    cancellationToken: destroyCancellationToken);
            }

            await SceneManager.LoadSceneAsync("MainMenu").ToUniTask();
        }

        public override void Show() => _pageRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageRoot.style.display = DisplayStyle.None;

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_btnReturnMenu != null) _btnReturnMenu.clicked -= OnReturnToMainMenuClicked;
        }
    }
}
