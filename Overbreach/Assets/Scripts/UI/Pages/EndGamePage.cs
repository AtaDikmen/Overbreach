using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using PrimeTween;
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

        private Label         _lblEarnedNX;
        private Label         _lblEarnedXP;
        private Label         _txtProfileLevel;
        private VisualElement _imgProgressFill;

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

            _lblEarnedNX     = root.Q<Label>("Lbl_EarnedNX");
            _lblEarnedXP     = root.Q<Label>("Lbl_EarnedXP");
            _txtProfileLevel = root.Q<Label>("Lbl_ProfileLevel");
            _imgProgressFill = root.Q<VisualElement>("Img_ProgressFill");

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
            int    inGameLevel, int    teamGold,
            int    earnedNX,    int    earnedXP,
            int    oldLevel,    int    newLevel, float oldXpPercentage, float newXpPercentage)
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible   = true;

            bool isVictory = (winningTeam == playerTeam);

            // Başlık ve Arkaplan Ayarları
            if(isVictory)
            {
                _lblResultTitle.style.color = new StyleColor(new Color(0.2f, 0.8f, 0.2f)); // Yeşilimsi
            }
            else
            {
                _lblResultTitle.style.color = new StyleColor(new Color(0.8f, 0.2f, 0.2f)); // Kırmızımsı
            }

            // Statik Verilerin Atanması
            _lblPlayerName.text = playerName;
            if(classSprite != null)
                _imgClassIcon.style.backgroundImage = new StyleBackground(classSprite);

            // Animasyon öncesi başlangıç değerleri
            _lblEarnedNX.text            = "+0 NX";
            _lblEarnedXP.text            = "+0 XP";
            _imgProgressFill.style.width = new Length(oldXpPercentage, LengthUnit.Percent);

            // Butonu gizle (Opacity 0)
            _btnReturnMenu.style.opacity = 0f;
            _btnReturnMenu.style.display = DisplayStyle.None;

            Show();

            // Dinamik Lokalizasyonu Çek ve Animasyonları Başlat
            LoadLocalizedDataAndAnimateAsync(isVictory, kills, deaths, assists, inGameLevel, teamGold, earnedNX, earnedXP, oldLevel, newLevel, oldXpPercentage, newXpPercentage).Forget();
        }

        private async UniTaskVoid LoadLocalizedDataAndAnimateAsync(
            bool isVictory,
            int  kills,       int deaths, int assists,
            int  inGameLevel, int teamGold,
            int  targetNX,    int targetXP,
            int  oldLevel,    int newLevel, float oldXpPercentage, float newXpPercentage)
        {
            string titleKey = isVictory ? "Victory" : "Defeat";
            _lblResultTitle.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, titleKey, TextCase.Upper);
            _lblKDA.text         = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_KDA", TextCase.AsIs, kills, deaths, assists);
            _lblInGameLvl.text   = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_InGameLevel", TextCase.AsIs, inGameLevel);
            _lblTeamGold.text    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_TeamGold", TextCase.AsIs, teamGold);
            
            if (_txtProfileLevel != null) 
                _txtProfileLevel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_ProfileLevel", TextCase.AsIs, oldLevel);

            await UniTask.Delay(500);

            // NX ve XP Sayacı (0'dan Kazanılana kadar)
            Tween.Custom(0, targetNX, duration: 1.5f, onValueChange: val => _lblEarnedNX.text = $"+{Mathf.RoundToInt(val)} NX");
            Tween.Custom(0, targetXP, duration: 1.5f, onValueChange: val => _lblEarnedXP.text = $"+{Mathf.RoundToInt(val)} XP");

            // --- İLERLEME BARI (SEVİYE ATLEMA / TAŞMA) ANİMASYONU ---

            if(oldLevel == newLevel)
            {
                // NORMAL DURUM: Seviye atlanmadı, barı eski %'den yeni %'ye doldur
                Tween.Custom(oldXpPercentage, newXpPercentage, duration: 2.0f, ease: Ease.OutQuad, onValueChange: val => { _imgProgressFill.style.width = new Length(val, LengthUnit.Percent); });
            }
            else
            {
                // LEVEL UP DURUMU: Bar önce %100'e dolacak, sıfırlanacak, sonra kalan dolacak.
                int levelsGained = newLevel - oldLevel;

                for(int i = 0; i < levelsGained; i++)
                {
                    float startPercentage = (i == 0) ? oldXpPercentage : 0f;

                    // Barı %100'e kadar doldur ve BEKLE (ToUniTask sayesinde animasyon bitmeden alt satıra geçmez)
                    await Tween.Custom(startPercentage, 100f, duration: 1.0f, ease: Ease.InQuad, onValueChange: val => { _imgProgressFill.style.width = new Length(val, LengthUnit.Percent); }).ToUniTask();

                    // --- LEVEL ATLANDI! ---
                    if (_txtProfileLevel != null)
                    {
                        int currentDisplayLevel = oldLevel + i + 1;
                        _txtProfileLevel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Stats_ProfileLevel", TextCase.AsIs, currentDisplayLevel);
                    }

                    // Barı sıfırla
                    _imgProgressFill.style.width = new Length(0, LengthUnit.Percent);
                }

                // Kalan (artan) XP'yi yeni seviyede doldur
                if(newXpPercentage > 0)
                {
                    Tween.Custom(0f, newXpPercentage, duration: 1.0f, ease: Ease.OutQuad, onValueChange: val => { _imgProgressFill.style.width = new Length(val, LengthUnit.Percent); });
                }
            }

            await UniTask.Delay(3000);
            _btnReturnMenu.style.display = DisplayStyle.Flex;
            Tween.Custom(0f, 1f, duration: 0.5f, onValueChange: val => _btnReturnMenu.style.opacity = val);
        }

        private void OnReturnToMainMenuClicked() => ReturnToMainMenuAsync().Forget();

        private async UniTaskVoid ReturnToMainMenuAsync()
        {
            _btnReturnMenu.SetEnabled(false);

            if(_realtime != null && _realtime.connected)
            {
                _realtime.Disconnect();
                await UniTask.WaitUntil(() => _realtime.disconnected);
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
