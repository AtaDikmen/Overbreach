using System.Collections.Generic;
using Core.Data;
using Core.Managers;
using Enums;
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

        private List<VisualElement> _towerSlots = new List<VisualElement>();
        private List<VisualElement> _unitSlots  = new List<VisualElement>();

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

            // Slots (Slot_Tower_0 ... Slot_Tower_2 şeklinde arar)
            for(int i = 0; i < 3; i++)
            {
                var tSlot = root.Q<VisualElement>($"Slot_Tower_{i}");
                var uSlot = root.Q<VisualElement>($"Slot_Unit_{i}");
                if(tSlot != null) _towerSlots.Add(tSlot);
                if(uSlot != null) _unitSlots.Add(uSlot);
            }

            RegisterCallbacks();
            base.Hide();
        }

        private void RegisterCallbacks()
        {
            _btnPrev.clicked += () => SwitchDeck(-1);
            _btnNext.clicked += () => SwitchDeck(1);

            _inputDeckName.RegisterValueChangedCallback(evt => { _userDataManager.LoadoutData.Decks[_currentDeckIndex].DeckName = evt.newValue; });

            _btnTabTowers.clicked += () =>
            {
                _isTowersTab = true;
                RefreshInventory();
            };
            _btnTabUnits.clicked += () =>
            {
                _isTowersTab = false;
                RefreshInventory();
            };

            uiDocument.rootVisualElement.Q<Button>("Btn_Back").clicked += () =>
            {
                _userDataManager.SaveLoadout();
                _uiManager.GoBack();
            };
        }

        public override void Show()
        {
            base.Show();
            _currentDeckIndex = _userDataManager.LoadoutData.ActiveDeckIndex;
            RefreshUI();
        }

        private void SwitchDeck(int direction)
        {
            _currentDeckIndex                            = (_currentDeckIndex + direction + 3) % 3;
            _userDataManager.LoadoutData.ActiveDeckIndex = _currentDeckIndex;
            RefreshUI();
        }

        private void RefreshUI()
        {
            var currentDeck = _userDataManager.LoadoutData.Decks[_currentDeckIndex];
            _inputDeckName.SetValueWithoutNotify(currentDeck.DeckName);

            UpdateSlotsUI(_towerSlots, currentDeck.SelectedTowers, true);
            UpdateSlotsUI(_unitSlots, currentDeck.SelectedUnits, false);
            RefreshInventory();
        }

        private void UpdateSlotsUI(List<VisualElement> slots, List<string> selectedIDs, bool isTower)
        {
            for(int i = 0; i < slots.Count; i++)
            {
                slots[i].Clear();

                if(i < selectedIDs.Count)
                {
                    string id = selectedIDs[i];

                    var icon = new VisualElement
                               {
                                   style =
                                   {
                                       backgroundImage = new StyleBackground(GetSpriteByID(id, isTower)),
                                       width           = Length.Percent(90),
                                       height          = Length.Percent(90)
                                   }
                               };

                    int indexToRemove = i;

                    icon.RegisterCallback<ClickEvent>(evt => UnequipItem(selectedIDs, indexToRemove));

                    slots[i].Add(icon);
                }
            }
        }

        private void RefreshInventory()
        {
            _scrollInventory.Clear();
            if(_isTowersTab)
            {
                foreach(var t in _contentRegistry.AllTowers)
                    if(_userDataManager.IsItemUnlocked(t.TowerID))
                        CreateInventoryCard(t.TowerID, t.NameKey, t.Icon, true);
            }
            else
            {
                foreach(var u in _contentRegistry.AllUnits)
                    if(_userDataManager.IsItemUnlocked(u.MinionID))
                        CreateInventoryCard(u.MinionID, u.NameKey, u.Icon, false);
            }
        }

        private void CreateInventoryCard(string id, string name, Sprite icon, bool isTower)
        {
            var card = itemCardTemplate.CloneTree();
            var root = card.Q<VisualElement>("CardRoot") ?? card.ElementAt(0);

            root.Q<VisualElement>("Img_ItemIcon").style.backgroundImage = new StyleBackground(icon);
            root.Q<Label>("Txt_ItemName").text                          = name;

            // Eğer zaten kuşatılmışsa görsel bir feedback verilebilir

            root.RegisterCallback<ClickEvent>(evt => EquipItem(id, isTower));
            _scrollInventory.Add(root);
        }

        private void EquipItem(string id, bool isTower)
        {
            var deck = _userDataManager.LoadoutData.Decks[_currentDeckIndex];
            var list = isTower ? deck.SelectedTowers : deck.SelectedUnits;

            if(list.Contains(id)) return; // Zaten ekli
            if(list.Count >= 3)
            {
                Debug.LogWarning("Kapasite dolu!");
                return;
            }

            list.Add(id);
            RefreshUI();
        }

        private void UnequipItem(List<string> list, int index)
        {
            list.RemoveAt(index);
            RefreshUI();
        }

        private Sprite GetSpriteByID(string id, bool isTower)
        {
            // Registry üzerinden sprite bulma mantığı
            if(isTower) return System.Array.Find(_contentRegistry.AllTowers, x => x.TowerID == id)?.Icon;
            return System.Array.Find(_contentRegistry.AllUnits, x => x.MinionID == id)?.Icon;
        }
    }
}
