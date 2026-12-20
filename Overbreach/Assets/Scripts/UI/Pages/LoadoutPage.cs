using System.Collections.Generic;
using Core.Data;
using Core.Managers;
using Enums;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class LoadoutPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Loadout;

        [Header("Templates")]
        [SerializeField] private VisualTreeAsset itemCardTemplate;

        private UserDataManager     _userDataManager;
        private GameContentRegistry _contentRegistry;
        private UIManager           _uiManager;

        // UI Referansları
        private Button     _btnPrev, _btnNext;
        private TextField  _inputDeckName;
        private Button     _btnTabTowers, _btnTabUnits;
        private ScrollView _scrollInventory;

        private readonly List<Button> _towerSlots = new();
        private readonly List<Button> _unitSlots = new();
        private VisualElement _markers;
        private Label _hint;
        private VisualElement _details;
        private Button _inspected;
        private readonly Dictionary<string, string> _strings = new();
        private string _equipHint = "Select a card to equip it or a slot to remove it.";
        private string _fullHint = "All slots are full. Select an equipped card to remove it.";
        private string _emptyHint = "No unlocked cards in this category.";
        private Deck CurrentDeck => _userDataManager.LoadoutData.Decks[_currentDeckIndex];
        private int  _currentDeckIndex = 0;
        private bool _isTowersTab      = true;

        [Inject]
        public void Construct(UserDataManager userDataManager, GameContentRegistry registry, UIManager uiManager)
        {
            _userDataManager = userDataManager;
            _contentRegistry = registry;
            _uiManager       = uiManager;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            // Header
            _btnPrev       = root.Q<Button>("Btn_PrevDeck");
            _btnNext       = root.Q<Button>("Btn_NextDeck");
            _inputDeckName = root.Q<TextField>("Input_DeckName");

            // Tabs
            _btnTabTowers    = root.Q<Button>("Btn_TabTowers");
            _btnTabUnits     = root.Q<Button>("Btn_TabUnits");
            _scrollInventory = root.Q<ScrollView>("Con_Inventory");

            _markers = root.Q("DeckMarkers");
            _hint = root.Q<Label>("Hint");
            _details = root.Q("ItemDetails");
            _details.style.display = DisplayStyle.None;
            MenuLayout.Fit(root, "Board", 1280, 720);
            _scrollInventory.contentContainer.style.paddingTop = 0;
            _scrollInventory.contentContainer.style.paddingBottom = 0;

            root.Q("Con_TowerSlots").Query<Button>().ToList(_towerSlots);
            root.Q("Con_UnitSlots").Query<Button>().ToList(_unitSlots);
            if (_userDataManager) _userDataManager.OnDataLoaded += DataReady;
            BindSlots(_towerSlots, true);
            BindSlots(_unitSlots, false);
            _btnPrev.clicked += () => SwitchDeck(-1);
            _btnNext.clicked += () => SwitchDeck(1);
            _inputDeckName.RegisterValueChangedCallback(evt => CurrentDeck.DeckName = evt.newValue);
            _btnTabTowers.clicked += () => SelectTab(true);
            _btnTabUnits.clicked += () => SelectTab(false);
            root.Q<Button>("Btn_Back").clicked += () =>
            {
                if (_userDataManager.IsDataLoaded) _userDataManager.SaveLoadout();
                _uiManager.GoBack();
            };
            base.Hide();
        }

        private int _translationVersion;

        protected override async UniTask TranslateUIAsync()
        {
            int version = ++_translationVersion;
            await UniTask.NextFrame();
            if (!this || version != _translationVersion) return;
            var root = uiDocument.rootVisualElement;
            var menu = LocalizationTable.Menu;
            var title = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout");
            if (!this || version != _translationVersion) return;
            root.Q<Label>("Title").text = title;
            root.Q<Button>("Btn_Back").text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");
            root.Q<Label>("Lbl_Inventory").text = await LocalizationService.GetLocalizedStringAsync(menu, "Inventory");
            _btnTabTowers.text = root.Q<Label>("Lbl_TowerSlots").text = await LocalizationService.GetLocalizedStringAsync(menu, "Towers");
            _btnTabUnits.text = root.Q<Label>("Lbl_UnitSlots").text = await LocalizationService.GetLocalizedStringAsync(menu, "Units");
            _equipHint = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout_Hint");
            _fullHint = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout_Full");
            _emptyHint = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout_Empty");
            foreach (var tower in _contentRegistry.AllTowers)
                await TranslateItem(tower.NameKey, tower.DescriptionKey);
            foreach (var unit in _contentRegistry.AllUnits)
                await TranslateItem(unit.NameKey, unit.DescriptionKey);
            if (root.style.display.value == DisplayStyle.Flex && _userDataManager.LoadoutData?.Decks?.Count > 0)
                SelectTab(_isTowersTab);
        }

        private async UniTask TranslateItem(string key, string description)
        {
            if (string.IsNullOrEmpty(description)) return;
            _strings[key] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, key);
            _strings[description] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, description);
        }

        private void BindSlots(List<Button> slots, bool towers)
        {
            for(int i = 0; i < slots.Count; i++)
            {
                int index = i;
                var slot = slots[i];
                itemCardTemplate.CloneTree(slot);
                slot.clicked += () =>
                {
                    var items = towers ? CurrentDeck.SelectedTowers : CurrentDeck.SelectedUnits;
                    if(index < items.Count) items.RemoveAt(index);
                    if (_isTowersTab == towers) RefreshSelection();
                    else SelectTab(towers);
                };
            }
        }

        public override void Show()
        {
            base.Show();
            bool available = _userDataManager.LoadoutData?.Decks?.Count > 0;
            uiDocument.rootVisualElement.Q(className: "panels").SetEnabled(available);
            if (!available)
            {
                _hint.text = _emptyHint;
                return;
            }
            _currentDeckIndex = System.Math.Clamp(_userDataManager.LoadoutData.ActiveDeckIndex, 0, _userDataManager.LoadoutData.Decks.Count - 1);
            _markers.Clear();
            foreach(var deck in _userDataManager.LoadoutData.Decks)
            {
                var marker = new VisualElement();
                marker.AddToClassList("marker");
                _markers.Add(marker);
            }
            RefreshDeck();
        }

        private void DataReady(PlayerProgress progress)
        {
            if (uiDocument.rootVisualElement.style.display.value == DisplayStyle.Flex) Show();
        }

        protected override void OnDestroy()
        {
            if (_userDataManager) _userDataManager.OnDataLoaded -= DataReady;
            base.OnDestroy();
        }

        private void SwitchDeck(int direction)
        {
            int count = _userDataManager.LoadoutData.Decks.Count;
            _currentDeckIndex = (_currentDeckIndex + direction + count) % count;
            _userDataManager.LoadoutData.ActiveDeckIndex = _currentDeckIndex;
            RefreshDeck();
        }

        private void RefreshDeck()
        {
            _inputDeckName.SetValueWithoutNotify(CurrentDeck.DeckName);
            for(int i = 0; i < _markers.childCount; i++)
                _markers[i].EnableInClassList("current", i == _currentDeckIndex);
            SelectTab(_isTowersTab);
        }

        private void SelectTab(bool towers)
        {
            _isTowersTab = towers;
            _btnTabTowers.EnableInClassList("current", towers);
            _btnTabUnits.EnableInClassList("current", !towers);
            _inspected = null;
            _details.style.display = DisplayStyle.None;
            _scrollInventory.Clear();
            _scrollInventory.scrollOffset = Vector2.zero;
            if(towers)
            {
                foreach(var t in _contentRegistry.AllTowers)
                {
                    var level = t.GetLevelData(1);
                    AddCard(t.TowerID, t.NameKey, t.Icon, t.DescriptionKey, level?.Cost ?? 0, level?.Stats.MaxHealth ?? 0);
                }
            }
            else
            {
                foreach(var u in _contentRegistry.AllUnits)
                    AddCard(u.MinionID, u.NameKey, u.Icon, u.DescriptionKey, u.Cost, u.Stats.MaxHealth);
            }
            if (_inspected == null) _uiManager.Stage?.PreviewItem(null);
            _scrollInventory.EnableInClassList("single-row", _scrollInventory.contentContainer.childCount <= 3);
            RefreshSelection();
        }

        private List<string> Selected => _isTowersTab ? CurrentDeck.SelectedTowers : CurrentDeck.SelectedUnits;
        private int Capacity => _isTowersTab ? _towerSlots.Count : _unitSlots.Count;

        private void AddCard(string id, string key, Sprite icon, string description, int cost, float hp)
        {
            if(!_userDataManager.IsItemUnlocked(id)) return;
            var card = new Button { name = id, userData = id };
            card.AddToClassList("card");
            itemCardTemplate.CloneTree(card);
            SetPortrait(card, key, icon);
            void Inspect()
            {
                if (_inspected == card) return;
                _inspected?.RemoveFromClassList("inspected");
                _inspected = card;
                _uiManager.Stage?.PreviewItem(id);
                card.AddToClassList("inspected");
                _details.style.display = DisplayStyle.Flex;
                _details.Q<Label>("DetailName").text = card.Q<Label>("Txt_ItemName").text;
                _details.Q<Label>("DetailHP").text = hp.ToString("0");
                _details.Q<Label>("DetailCost").text = cost.ToString();
                _details.Q<Label>("DetailDescription").text = _strings.GetValueOrDefault(description ?? "", "");
            }
            card.RegisterCallback<PointerEnterEvent>(_ => Inspect());
            card.RegisterCallback<FocusInEvent>(_ => Inspect());
            if (_inspected == null) Inspect();
            card.clicked += () =>
            {
                Inspect();
                if(!Selected.Remove(id) && Selected.Count < Capacity)
                    Selected.Add(id);
                RefreshSelection();
            };
            _scrollInventory.Add(card);
        }

        private void RefreshSelection()
        {
            UpdateSlots(_towerSlots, CurrentDeck.SelectedTowers, true);
            UpdateSlots(_unitSlots, CurrentDeck.SelectedUnits, false);
            foreach(var card in _scrollInventory.contentContainer.Children())
            {
                bool equipped = Selected.Contains((string)card.userData);
                card.EnableInClassList("equipped", equipped);
                card.EnableInClassList("unavailable", !equipped && Selected.Count >= Capacity);
            }
            UpdateHint();
        }

        private void UpdateHint()
        {
            _hint.text = _scrollInventory.contentContainer.childCount == 0 ? _emptyHint :
                         Selected.Count >= Capacity ? _fullHint : _equipHint;
        }

        private void UpdateSlots(List<Button> slots, List<string> items, bool towers)
        {
            var count = uiDocument.rootVisualElement.Q<Label>(towers ? "TowerCount" : "UnitCount");
            count.EnableInClassList("complete", items.Count == slots.Count);
            count.text = $"{items.Count} / {slots.Count}";
            for(int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                slot.EnableInClassList("empty", i >= items.Count);
                if(i >= items.Count) continue;
                string id = items[i];
                if(towers)
                {
                    var tower = System.Array.Find(_contentRegistry.AllTowers, t => t.TowerID == id);
                    SetPortrait(slot, tower?.NameKey ?? id, tower?.Icon);
                }
                else
                {
                    var unit = System.Array.Find(_contentRegistry.AllUnits, u => u.MinionID == id);
                    SetPortrait(slot, unit?.NameKey ?? id, unit?.Icon);
                }
            }
        }

        private void SetPortrait(Button button, string key, Sprite icon)
        {
            var portrait = button.Q("Img_ItemIcon");
            portrait.style.backgroundImage = new StyleBackground(icon);
            button.Q<Label>("Txt_ItemName").text = _strings.GetValueOrDefault(key, key.Replace("Twr_", "").Replace('_', ' '));
        }
    }
}
