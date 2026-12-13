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
            var board = root.Q("Board");
            root.Q("Root").RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if(size.x <= 0 || size.y <= 0) return;
                float scale = Mathf.Min(size.x / 1280f, size.y / 720f);
                board.style.scale = new Scale(new Vector3(scale, scale, 1));
            });

            root.Q("Con_TowerSlots").Query<Button>().ToList(_towerSlots);
            root.Q("Con_UnitSlots").Query<Button>().ToList(_unitSlots);
            BindSlots(_towerSlots, true);
            BindSlots(_unitSlots, false);
            _btnPrev.clicked += () => SwitchDeck(-1);
            _btnNext.clicked += () => SwitchDeck(1);
            _inputDeckName.RegisterValueChangedCallback(evt => CurrentDeck.DeckName = evt.newValue);
            _btnTabTowers.clicked += () => SelectTab(true);
            _btnTabUnits.clicked += () => SelectTab(false);
            root.Q<Button>("Btn_Back").clicked += () =>
            {
                _userDataManager.SaveLoadout();
                _uiManager.GoBack();
            };
            base.Hide();
        }

        protected override async UniTask TranslateUIAsync()
        {
            var root = uiDocument.rootVisualElement;
            var menu = LocalizationTable.Menu;
            root.Q<Label>("Title").text = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout");
            root.Q<Button>("Btn_Back").text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");
            root.Q<Label>("Lbl_Inventory").text = await LocalizationService.GetLocalizedStringAsync(menu, "Inventory");
            _btnTabTowers.text = root.Q<Label>("Lbl_TowerSlots").text = await LocalizationService.GetLocalizedStringAsync(menu, "Towers");
            _btnTabUnits.text = root.Q<Label>("Lbl_UnitSlots").text = await LocalizationService.GetLocalizedStringAsync(menu, "Units");
            _equipHint = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout_Hint");
            _fullHint = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout_Full");
            _emptyHint = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout_Empty");
            if(root.style.display.value == DisplayStyle.Flex) UpdateHint();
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
                    SelectTab(towers);
                };
            }
        }

        public override void Show()
        {
            base.Show();
            _currentDeckIndex = _userDataManager.LoadoutData.ActiveDeckIndex;
            _markers.Clear();
            foreach(var deck in _userDataManager.LoadoutData.Decks)
            {
                var marker = new VisualElement();
                marker.AddToClassList("marker");
                _markers.Add(marker);
            }
            RefreshDeck();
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
            _scrollInventory.Clear();
            _scrollInventory.scrollOffset = Vector2.zero;
            if(towers)
            {
                foreach(var t in _contentRegistry.AllTowers)
                    AddCard(t.TowerID, t.NameKey, t.Icon);
            }
            else
            {
                foreach(var u in _contentRegistry.AllUnits)
                    AddCard(u.MinionID, u.NameKey, u.Icon);
            }
            RefreshSelection();
        }

        private List<string> Selected => _isTowersTab ? CurrentDeck.SelectedTowers : CurrentDeck.SelectedUnits;
        private int Capacity => _isTowersTab ? _towerSlots.Count : _unitSlots.Count;

        private void AddCard(string id, string key, Sprite icon)
        {
            if(!_userDataManager.IsItemUnlocked(id)) return;
            var card = new Button { userData = id };
            card.AddToClassList("card");
            itemCardTemplate.CloneTree(card);
            SetPortrait(card, key, icon);
            card.clicked += () =>
            {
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
                card.EnableInClassList("equipped", Selected.Contains((string)card.userData));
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

        private static void SetPortrait(Button button, string key, Sprite icon)
        {
            var portrait = button.Q("Img_ItemIcon");
            portrait.style.backgroundImage = new StyleBackground(icon);
            button.Q<Label>("Txt_ItemName").text = key.Replace("Twr_", "").Replace("HealerDrone", "Healer Drone").Replace('_', ' ');
        }
    }
}
