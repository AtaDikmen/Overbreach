using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class UserProfilePage : UIPage
    {
        public override UIPageType PageType => UIPageType.UserProfile;

        private GameContentRegistry _content;
        private UserDataManager _user;
        private UIManager _ui;
        private MainMenuPage _menu;
        private VisualElement _root;
        private readonly Button[] _tabs = new Button[3];
        private readonly ScrollView[] _lists = new ScrollView[3];
        private static readonly string[] Categories = { "Classes", "Units", "Towers" };
        private int _active;

        [Inject]
        public void Construct(GameContentRegistry contentRegistry, UserDataManager userDataManager, UIManager uiManager)
        {
            _content = contentRegistry;
            _user = userDataManager;
            _ui = uiManager;
        }

        private void Awake()
        {
            var document = uiDocument.rootVisualElement;
            MenuLayout.Fit(document, "Board", 1200, 700);
            _root = document.Q("Root");
            _root.Q<Button>("Btn_Back").clicked += () => _ui.GoBack();
            for (int i = 0; i < Categories.Length; i++)
            {
                int tab = i;
                _tabs[i] = _root.Q<Button>("Btn_Tab" + Categories[i]);
                _tabs[i].clicked += () => SwitchTab(tab);
                _lists[i] = _root.Q<ScrollView>("Con_" + Categories[i]);
                _lists[i].contentContainer.style.paddingTop = 0;
                _lists[i].contentContainer.style.paddingBottom = 0;
            }
            SwitchTab(0);
            base.Hide();
        }

        protected override void Start()
        {
            _menu = _ui.GetPage<MainMenuPage>(UIPageType.MainMenu);
            _menu.DisplayNameChanged += SetName;
            _user.OnDataLoaded += DataReady;
            _user.OnItemUnlocked += ItemUnlocked;
            if (_ui.Stage) _ui.Stage.Changed += HighlightHero;
            base.Start();
        }

        public override void Show()
        {
            base.Show();
            SetName(_menu.DisplayName);
            DrawStats();
            DrawCards();
            SwitchTab(_active);
        }

        private void SetName(string value)
        {
            var label = _root.Q<Label>("Nickname");
            label.text = value;
            label.tooltip = value;
        }

        private void DrawStats()
        {
            var progress = _user.ProgressData;
            int level = Mathf.Max(1, progress?.Level ?? 1);
            int xp = progress?.XP ?? 0;
            int required = level * 1000;
            _root.Q<Label>("Level").text = $"Lv. {level}";
            _root.Q<Label>("Balance").text = _user.IsDataLoaded ? $"{_user.CurrentCoins:N0} NX" : "— NX";
            _root.Q<Label>("Progress").text = $"{xp:N0} / {required:N0} XP";
            _root.Q("Fill").style.width = Length.Percent(Mathf.Clamp01((float)xp / required) * 100);
        }

        private void SwitchTab(int tab)
        {
            _active = tab;
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].EnableInClassList("selected", i == tab);
                _lists[i].style.display = i == tab ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void DataReady(PlayerProgress progress)
        {
            if (_root.style.display.value != DisplayStyle.Flex) return;
            DrawStats();
            DrawCards();
        }

        private void ItemUnlocked(string id)
        {
            if (_root.style.display.value == DisplayStyle.Flex) DrawCards();
        }

        private void DrawCards()
        {
            foreach (var list in _lists) list.Clear();
            foreach (var hero in _content.AllClasses)
                AddCard(0, hero.ClassID, hero.NameKey, hero.Icon);
            foreach (var unit in _content.AllUnits)
                AddCard(1, unit.MinionID, unit.NameKey, unit.Icon);
            foreach (var tower in _content.AllTowers)
                AddCard(2, tower.TowerID, tower.NameKey.Replace("Twr_", ""), tower.Icon);
            HighlightHero();
        }

        private void AddCard(int tab, string id, string key, Sprite icon)
        {
            bool unlocked = _user.IsItemUnlocked(id);
            var card = new Button { name = key, focusable = tab == 0 };
            card.AddToClassList("portrait-card");
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList("art");
            if (icon) image.style.backgroundImage = new StyleBackground(icon);
            card.Add(image);
            var label = new Label(key.Replace('_', ' ')) { pickingMode = PickingMode.Ignore };
            card.Add(label);
            if (!unlocked)
            {
                card.AddToClassList("locked");
                var padlock = new VisualElement { pickingMode = PickingMode.Ignore };
                padlock.AddToClassList("padlock");
                card.Add(padlock);
            }
            if (tab == 0)
            {
                TranslateClass(label, key).Forget();
                card.clicked += () =>
                {
                    var stage = _ui.Stage;
                    if (!stage) return;
                    for (int i = 0; i < stage.Heroes.Count; i++)
                        if (stage.Heroes[i].key == key) stage.Select(i);
                };
            }
            else card.pickingMode = PickingMode.Ignore;
            _lists[tab].Add(card);
        }

        private void HighlightHero()
        {
            if (!_ui.Stage) return;
            var selected = _ui.Stage.Heroes[_ui.Stage.Index];
            _root.Q("Avatar").style.backgroundImage = new StyleBackground(selected.portrait);
            foreach (var card in _lists[0].contentContainer.Children())
                card.EnableInClassList("chosen", card.name == selected.key);
        }

        private async UniTaskVoid TranslateClass(Label label, string key)
        {
            label.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, key);
        }

        protected override async UniTask TranslateUIAsync()
        {
            _root.Q<Label>("Lbl_Profile").text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Profile");
            _root.Q<Button>("Btn_Back").text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");
            for (int i = 0; i < _tabs.Length; i++)
                _tabs[i].text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, Categories[i]);
            if (_root.style.display.value == DisplayStyle.Flex) DrawCards();
        }

        protected override void OnDestroy()
        {
            if (_menu) _menu.DisplayNameChanged -= SetName;
            if (_user)
            {
                _user.OnDataLoaded -= DataReady;
                _user.OnItemUnlocked -= ItemUnlocked;
            }
            if (_ui && _ui.Stage) _ui.Stage.Changed -= HighlightHero;
            base.OnDestroy();
        }
    }
}
