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

        private readonly List<Button>                                   _towerSlots = new();
        private readonly List<Button>                                   _unitSlots  = new();
        private          VisualElement                                  _markers;
        private          Label                                          _hint;
        private          VisualElement                                  _details;
        private          Button                                         _inspected;
        private readonly Dictionary<string, string>                     _strings = new();
        private          Button                                         _undo, _back;
        private          string                                         _pending;
        private          bool                                           _saving, _saveFailed;
        private readonly Stack<(int deck, bool towers, string[] cards)> _history = new();
        private          bool                                           Tr          => Character.Combat.SkillReadout.Turkish;
        private          bool                                           Ready       => _userDataManager.LoadoutData?.Decks?.Count > 0;
        private          VisualElement                                  Root        => uiDocument.rootVisualElement;
        private          VisualElement                                  Cards       => _scrollInventory.contentContainer;
        private          Deck                                           CurrentDeck => _userDataManager.LoadoutData.Decks[_currentDeckIndex];
        private          int                                            _currentDeckIndex = 0;
        private          bool                                           _isTowersTab      = true;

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

            root.Q("Curtain").generateVisualContent   += ctx => MenuLayout.DrawCurtain(ctx);
            root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            _undo                                     =  root.Q<Button>("Undo");
            _undo.clicked                             += Undo;
            _back                                     =  root.Q<Button>("Btn_Back");
            _back.clicked                             += () => SaveAndReturn().Forget();
            root.Q<Button>("PrevModel").clicked       += () => Browse(-1);
            root.Q<Button>("NextModel").clicked       += () => Browse(1);
            MenuLayout.BindRotation(root.Q("TurnModel"), degrees => _uiManager.Stage?.TurnPreview(degrees));

            // Header
            _btnPrev       = root.Q<Button>("Btn_PrevDeck");
            _btnNext       = root.Q<Button>("Btn_NextDeck");
            _inputDeckName = root.Q<TextField>("Input_DeckName");

            // Tabs
            _btnTabTowers    = root.Q<Button>("Btn_TabTowers");
            _btnTabUnits     = root.Q<Button>("Btn_TabUnits");
            _scrollInventory = root.Q<ScrollView>("Con_Inventory");

            _markers               = root.Q("DeckMarkers");
            _hint                  = root.Q<Label>("Hint");
            _details               = root.Q("ItemDetails");
            _details.style.display = DisplayStyle.None;
            MenuLayout.Fit(root, "Board", 1280, 720);
            _scrollInventory.contentContainer.style.paddingTop    = 0;
            _scrollInventory.contentContainer.style.paddingBottom = 0;

            root.Q("Con_TowerSlots").Query<Button>().ToList(_towerSlots);
            root.Q("Con_UnitSlots").Query<Button>().ToList(_unitSlots);

            BindSlots(_towerSlots, true);
            BindSlots(_unitSlots, false);
            _btnPrev.clicked += () => SwitchDeck(-1);
            _btnNext.clicked += () => SwitchDeck(1);
            _inputDeckName.RegisterValueChangedCallback(evt =>
            {
                if(Ready) CurrentDeck.DeckName = evt.newValue;
            });
            _btnTabTowers.clicked += () => SelectTab(true);
            _btnTabUnits.clicked  += () => SelectTab(false);
            base.Hide();
        }

        protected override void Start()
        {
            _userDataManager.OnDataLoaded += DataReady;
            base.Start();
        }

        private async UniTaskVoid SaveAndReturn()
        {
            if(_saving) return;
            if(!Ready || _saveFailed)
            {
                _uiManager.GoBack();
                return;
            }
            _saving = true;
            Root.Q("Board").SetEnabled(false);
            Root.Q<Label>("SaveText").text = Tr ? "Kaydediliyor…" : "Saving…";
            bool saved = false;
            try
            {
                saved = await _userDataManager.SaveLoadoutAsync();
            }
            catch(System.Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                _saving = false;
                if(this) Root.Q("Board").SetEnabled(true);
            }
            if(!this) return;
            if(saved) _uiManager.GoBack();
            else
            {
                _saveFailed = true;
                Root.Q("DeckPanels").SetEnabled(false);
                UpdateHint();
            }
        }

        private int _translationVersion;

        protected override async UniTask TranslateUIAsync()
        {
            int version = ++_translationVersion;
            await UniTask.NextFrame();
            if(!this || version != _translationVersion) return;
            var root  = uiDocument.rootVisualElement;
            var menu  = LocalizationTable.Menu;
            var title = await LocalizationService.GetLocalizedStringAsync(menu, "Loadout");
            if(!this || version != _translationVersion) return;
            root.Q<Label>("Title").text = title;
            SetLabels();
            root.Q<Label>("Lbl_Inventory").text = await LocalizationService.GetLocalizedStringAsync(menu, "Inventory");
            _btnTabTowers.text                  = root.Q<Label>("Lbl_TowerSlots").text = await LocalizationService.GetLocalizedStringAsync(menu, "Towers");
            _btnTabUnits.text                   = root.Q<Label>("Lbl_UnitSlots").text  = await LocalizationService.GetLocalizedStringAsync(menu, "Units");
            foreach(var tower in _contentRegistry.AllTowers)
                await TranslateItem(tower.NameKey, tower.DescriptionKey);
            foreach(var unit in _contentRegistry.AllUnits)
                await TranslateItem(unit.NameKey, unit.DescriptionKey);
            if(this && version == _translationVersion && root.style.display.value == DisplayStyle.Flex && Ready)
                SelectTab(_isTowersTab);
        }

        private async UniTask TranslateItem(string key, string description)
        {
            _strings[key] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, key);
            if(string.IsNullOrEmpty(description)) return;
            _strings[description] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, description);
        }

        private void SetLabels()
        {
            Root.Q<Label>("HealthTitle").text      = Tr ? "Can" : "Health";
            Root.Q<Label>("RangeTitle").text       = Tr ? "Menzil" : "Range";
            Root.Q<Label>("CostTitle").text        = Tr ? "Maliyet" : "Cost";
            Root.Q<Label>("SpinHint").text         = Tr ? "Döndürmek için sürükle" : "Drag to rotate";
            _inputDeckName.tooltip                 = Tr ? "Deste adını düzenle" : "Rename deck";
            _inputDeckName.textEdition.placeholder = Tr ? "Deste adı" : "Deck name";
            if(!_saving) UpdateHint();
        }

        private void BindSlots(List<Button> slots, bool towers)
        {
            for(int i = 0; i < slots.Count; i++)
            {
                int index      = i;
                var background = new VisualElement { pickingMode = PickingMode.Ignore };
                background.AddToClassList("art-back");
                background.generateVisualContent += ctx =>
                {
                    var size = ctx.visualElement.contentRect.size;
                    var wash = towers ? new Color32(202, 147, 69, 110) : new Color32(76, 166, 168, 110);
                    MenuLayout.Strip(ctx, 0, 0, size.x, size.y, new Color32(wash.r, wash.g, wash.b, 0), wash, true);
                };
                slots[i].Add(background);
                itemCardTemplate.CloneTree(slots[i]);
                slots[i].clicked += () => PickSlot(towers, index);
            }
        }

        private void PickSlot(bool towers, int index)
        {
            if(_pending != null && towers != _isTowersTab) return;
            if(_isTowersTab != towers) SelectTab(towers);
            if(index >= Selected.Count) return;
            Remember();
            if(_pending != null) Selected[index] = _pending;
            else Selected.RemoveAt(index);
            _pending = null;
            RefreshSelection();
        }

        private void Remember() => _history.Push((_currentDeckIndex, _isTowersTab, Selected.ToArray()));

        private void Undo()
        {
            if(_saveFailed)
            {
                _saveFailed = false;
                Root.Q("DeckPanels").SetEnabled(true);
                SaveAndReturn().Forget();
                return;
            }
            if(_pending != null)
            {
                _pending = null;
                RefreshSelection();
                return;
            }
            if(_history.Count == 0) return;
            var edit                                                         = _history.Pop();
            _currentDeckIndex = _userDataManager.LoadoutData.ActiveDeckIndex = edit.deck;
            _isTowersTab      = edit.towers;
            Selected.Clear();
            Selected.AddRange(edit.cards);
            RefreshDeck();
        }

        public override void Show()
        {
            base.Show();
            _history.Clear();
            _pending    = null;
            _saveFailed = false;
            Root.Q("DeckPanels").SetEnabled(Ready);
            if(!Ready)
            {
                SetLabels();
                return;
            }
            var decks = _userDataManager.LoadoutData.Decks;
            _currentDeckIndex = Mathf.Clamp(_userDataManager.LoadoutData.ActiveDeckIndex, 0, decks.Count - 1);
            SetLabels();
            _markers.Clear();
            for(int i = 0; i < decks.Count; i++)
            {
                int index = i;
                var marker = new Button(() => SwitchDeck(index - _currentDeckIndex))
                             {
                                 text = i < 3 ? new string('I', i + 1) : (i + 1).ToString()
                             };
                marker.AddToClassList("marker");
                _markers.Add(marker);
            }
            RefreshDeck();
        }

        private void DataReady(PlayerProgress progress)
        {
            if(uiDocument.rootVisualElement.style.display.value == DisplayStyle.Flex) Show();
        }

        protected override void OnDestroy()
        {
            if(_userDataManager) _userDataManager.OnDataLoaded -= DataReady;
            base.OnDestroy();
        }

        private void SwitchDeck(int direction)
        {
            int count = _userDataManager.LoadoutData.Decks.Count;
            _currentDeckIndex                            = (_currentDeckIndex + direction + count) % count;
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
            _inspected                       = null;
            _pending                         = null;
            Root.Q<Label>("DetailKind").text = towers ? (Tr ? "KULE" : "TOWER") : (Tr ? "BİRLİK" : "UNIT");
            _details.style.display           = DisplayStyle.None;
            _scrollInventory.EnableInClassList("towers", towers);
            _scrollInventory.Clear();
            _scrollInventory.scrollOffset = Vector2.zero;
            if(towers)
            {
                foreach(var t in _contentRegistry.AllTowers)
                {
                    var level = t.GetLevelData(1);
                    AddCard(t.TowerID, t.NameKey, t.Icon, t.DescriptionKey, level?.Cost ?? 0, level?.Stats.MaxHealth ?? 0, level?.AttackRange ?? 0);
                }
            }
            else
            {
                foreach(var u in _contentRegistry.AllUnits)
                    AddCard(u.MinionID, u.NameKey, u.Icon, u.DescriptionKey, u.Cost, u.Stats.MaxHealth, u.AttackRange);
            }
            if(_inspected == null) _uiManager.Stage?.PreviewItem(null);
            Root.Q<Label>("ItemCount").text = Cards.childCount.ToString("00");
            RefreshSelection();
        }

        private List<string> Selected => _isTowersTab ? CurrentDeck.SelectedTowers : CurrentDeck.SelectedUnits;
        private int          Capacity => _isTowersTab ? _towerSlots.Count : _unitSlots.Count;

        private void Browse(int direction)
        {
            if(Cards.childCount == 0 || _pending != null) return;
            int index = (Cards.IndexOf(_inspected) + direction + Cards.childCount) % Cards.childCount;
            var card  = (Button)Cards[index];
            card.Focus();
            _scrollInventory.ScrollTo(card);
        }

        private void AddCard(string id, string key, Sprite icon, string description, int cost, float hp, float range)
        {
            var card = new Button { name = id, userData = id };
            card.AddToClassList("card");
            itemCardTemplate.CloneTree(card);
            SetPortrait(card, key, icon);
            var price = new Label(cost.ToString()) { pickingMode = PickingMode.Ignore };
            price.AddToClassList("price");
            card.Add(price);
            var coin = new VisualElement { pickingMode = PickingMode.Ignore };
            coin.AddToClassList("cost-icon");
            card.Add(coin);

            void Inspect()
            {
                if(_inspected == card || _pending != null) return;
                _inspected?.RemoveFromClassList("inspected");
                _inspected = card;
                _uiManager.Stage?.PreviewItem(id);
                card.AddToClassList("inspected");
                _details.style.display                      = DisplayStyle.Flex;
                _details.Q<Label>("DetailName").text        = card.Q<Label>("Txt_ItemName").text;
                _details.Q<Label>("DetailHP").text          = hp.ToString("0");
                _details.Q<Label>("DetailRange").text       = range.ToString("0.#");
                _details.Q<Label>("DetailCost").text        = cost.ToString();
                _details.Q<Label>("DetailDescription").text = _strings.GetValueOrDefault(description ?? "", "");
            }

            card.RegisterCallback<PointerEnterEvent>(_ => Inspect());
            card.RegisterCallback<FocusInEvent>(_ => Inspect());
            if(_inspected == null) Inspect();
            card.clicked += () =>
            {
                bool cancel = _pending == id;
                _pending = null;
                Inspect();
                if(!cancel) ToggleCard(id);
                RefreshSelection();
            };
            _scrollInventory.Add(card);
        }

        private void ToggleCard(string id)
        {
            if(Selected.Count >= Capacity && !Selected.Contains(id))
            {
                _pending = id;
                return;
            }
            Remember();
            if(!Selected.Remove(id)) Selected.Add(id);
        }

        private void RefreshSelection()
        {
            UpdateSlots(_towerSlots, CurrentDeck.SelectedTowers, true);
            UpdateSlots(_unitSlots, CurrentDeck.SelectedUnits, false);
            foreach(var card in Cards.Children())
            {
                string id = (string)card.userData;
                card.EnableInClassList("equipped", Selected.Contains(id));
                card.EnableInClassList("pending", id == _pending);
            }
            UpdateHint();
        }

        private void UpdateHint()
        {
            _back.SetEnabled(_pending == null);
            Root.Q("PrevModel").SetEnabled(_pending == null);
            Root.Q("NextModel").SetEnabled(_pending == null);
            _undo.SetEnabled(_saveFailed || _pending != null || _history.Count > 0);
            _undo.text = _saveFailed ? (Tr ? "Tekrar dene" : "Retry") :
                _pending != null     ? (Tr ? "Vazgeç" : "Cancel") : (Tr ? "Geri al" : "Undo");
            Root.Q<Label>("SaveText").text = _saveFailed || !Ready ? (Tr ? "Geri" : "Back") :
                (Tr ? "Kaydet ve dön" : "Save & return");
            if(_saveFailed) _hint.text                     = Tr ? "Kaydedilemedi. Tekrar dene veya kaydetmeden dön." : "Save failed. Retry or return without saving.";
            else if(!Ready) _hint.text                     = Tr ? "Desteler henüz yüklenmedi." : "Decks have not loaded yet.";
            else if(_pending != null) _hint.text           = Tr ? "Değiştirmek istediğin yuvayı seç." : "Choose the slot you want to replace.";
            else if(Selected.Count >= Capacity) _hint.text = Tr ? "Değiştirmek için yeni bir kart, ardından bir yuva seç." : "Pick a new card, then a slot to replace.";
            else _hint.text                                = Tr ? "Eklemek için karta, çıkarmak için dolu yuvaya tıkla." : "Select a card to equip it or a filled slot to remove it.";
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
                slot.SetEnabled(_pending == null || _isTowersTab == towers);
                slot.EnableInClassList("target", _pending != null && _isTowersTab == towers);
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
            portrait.style.backgroundImage       = new StyleBackground(icon);
            button.Q<Label>("Txt_ItemName").text = _strings.GetValueOrDefault(key, key.Replace("Twr_", "").Replace('_', ' '));
        }
    }
}
