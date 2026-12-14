using Cysharp.Threading.Tasks;
using Enums;
using Core.Data;
using Core.Managers;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class UserProfilePage : UIPage
    {
        public override UIPageType PageType => UIPageType.UserProfile;

        // YENİ: UI Builder'da hazırladığımız kart şablonunu (UXML) buraya atayacağız
        [Header("Templates")]
        [SerializeField] private VisualTreeAsset itemCardTemplate;

        private GameContentRegistry _contentRegistry;
        private UserDataManager     _userDataManager;
        private UIManager           _uiManager;

        private Label  _lblProfile;
        private Button _btnBack;

        private Button _btnTabClasses;
        private Button _btnTabUnits;
        private Button _btnTabTowers;

        private VisualElement _imgClassesSelected;
        private VisualElement _imgUnitsSelected;
        private VisualElement _imgTowersSelected;

        // Bunlar artık UI Builder'da birer ScrollView olmalı
        private ScrollView _conClasses;
        private ScrollView _conUnits;
        private ScrollView _conTowers;

        private VisualElement _currentActiveContainer;
        private VisualElement _currentActiveIndicator;

        private bool _isContentPopulated = false;

        [Inject]
        public void Construct(GameContentRegistry contentRegistry, UserDataManager userDataManager, UIManager uiManager)
        {
            _contentRegistry = contentRegistry;
            _userDataManager = userDataManager;
            _uiManager       = uiManager;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _lblProfile = root.Q<Label>("Lbl_Profile");
            _btnBack    = root.Q<Button>("Btn_Back");

            _btnTabClasses = root.Q<Button>("Btn_TabClasses");
            _btnTabUnits   = root.Q<Button>("Btn_TabUnits");
            _btnTabTowers  = root.Q<Button>("Btn_TabTowers");

            _imgClassesSelected = root.Q<VisualElement>("Tab_Classes")?.Q<VisualElement>("Img_Selected");
            _imgUnitsSelected   = root.Q<VisualElement>("Tab_Units")?.Q<VisualElement>("Img_Selected");
            _imgTowersSelected  = root.Q<VisualElement>("Tab_Towers")?.Q<VisualElement>("Img_Selected");

            // ScrollView olarak referans alıyoruz
            _conClasses = root.Q<ScrollView>("Con_Classes");
            _conUnits   = root.Q<ScrollView>("Con_Units");
            _conTowers  = root.Q<ScrollView>("Con_Towers");

            RegisterCallbacks();
            _userDataManager.OnItemUnlocked += HandleItemUnlocked;

            // --- BAŞLANGIÇ DURUMU (DEFAULT STATE) ---
            if(_imgClassesSelected != null) _imgClassesSelected.style.display = DisplayStyle.None;
            if(_imgUnitsSelected != null) _imgUnitsSelected.style.display     = DisplayStyle.None;
            if(_imgTowersSelected != null) _imgTowersSelected.style.display   = DisplayStyle.None;

            _currentActiveContainer = _conClasses;
            _currentActiveIndicator = _imgClassesSelected;

            if(_currentActiveIndicator != null) _currentActiveIndicator.style.display = DisplayStyle.Flex;

            if(_conUnits != null) _conUnits.style.display   = DisplayStyle.None;
            if(_conTowers != null) _conTowers.style.display = DisplayStyle.None;

            base.Hide();
        }

        protected override async UniTask TranslateUIAsync()
        {
            _lblProfile.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Profile");
            _btnBack.text    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");

            _btnTabClasses.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Classes");
            _btnTabUnits.text   = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Units");
            _btnTabTowers.text  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Towers");
        }

        private void RegisterCallbacks()
        {
            if(_btnBack != null) _btnBack.clicked += OnBackClicked;

            if(_btnTabClasses != null) _btnTabClasses.clicked += () => SwitchTab(_conClasses, _imgClassesSelected);
            if(_btnTabUnits != null) _btnTabUnits.clicked     += () => SwitchTab(_conUnits, _imgUnitsSelected);
            if(_btnTabTowers != null) _btnTabTowers.clicked   += () => SwitchTab(_conTowers, _imgTowersSelected);
        }

        private void OnBackClicked()
        {
            _uiManager.GoBack();
        }

        public override void Show()
        {
            base.Show();

            if(!_isContentPopulated && _userDataManager.IsDataLoaded)
            {
                PopulateAllContainers();
                _isContentPopulated = true;
            }
        }

        private void SwitchTab(VisualElement targetContainer, VisualElement targetIndicator)
        {
            if(targetContainer == null || _currentActiveContainer == targetContainer) return;

            if(_currentActiveIndicator != null)
                _currentActiveIndicator.style.display = DisplayStyle.None;

            _currentActiveIndicator = targetIndicator;

            if(_currentActiveIndicator != null)
                _currentActiveIndicator.style.display = DisplayStyle.Flex;

            var previousContainer = _currentActiveContainer;
            _currentActiveContainer = targetContainer;

            Tween.Custom(1f, 0f, duration: 0.15f, onValueChange: val => { previousContainer.style.opacity = val; }).OnComplete(() =>
            {
                previousContainer.style.display = DisplayStyle.None;

                targetContainer.style.display = DisplayStyle.Flex;
                Tween.Custom(0f, 1f, duration: 0.15f, onValueChange: val => { targetContainer.style.opacity = val; });
            });
        }

        private void PopulateAllContainers()
        {
            if(_contentRegistry == null) return;

            _conClasses?.Clear();
            _conUnits?.Clear();
            _conTowers?.Clear();

            if(_contentRegistry.AllClasses != null && _conClasses != null)
            {
                foreach(var classData in _contentRegistry.AllClasses)
                    CreateItemCard(_conClasses, classData.ClassID, classData.NameKey, classData.Icon);
            }

            if(_contentRegistry.AllUnits != null && _conUnits != null)
            {
                // NOT: Önceki kodda unitData.NameKey vs vardı, burayı kendi class yapına göre düzelt
                foreach(var unitData in _contentRegistry.AllUnits)
                    CreateItemCard(_conUnits, unitData.MinionID, unitData.NameKey, unitData.Icon);
            }

            if(_contentRegistry.AllTowers != null && _conTowers != null)
            {
                foreach(var towerData in _contentRegistry.AllTowers)
                    CreateItemCard(_conTowers, towerData.TowerID, towerData.NameKey.Replace("Twr_", ""), towerData.Icon);
            }
        }

        private void CreateItemCard(VisualElement parentContainer, string itemID, string itemName, Sprite icon)
        {
            if(itemCardTemplate == null)
            {
                Debug.LogError("[UserProfilePage] ItemCardTemplate atanmamış!");
                return;
            }

            // 1. Şablonu oluştur (Bu bize istemediğimiz TemplateContainer'ı verir)
            TemplateContainer templateInstance = itemCardTemplate.Instantiate();

            // 2. ÇOK KRİTİK: TemplateContainer'ın içindeki İLK çocuğu alıyoruz. 
            // Bu senin UI Builder'da tasarladığın asıl Root elementindir! (Örn: CardRoot)
            VisualElement actualCardRoot = templateInstance.ElementAt(0);

            // 3. Elemanları UXML'deki asıl Root'un içinden buluyoruz
            var imgIcon = actualCardRoot.Q<VisualElement>("Img_ItemIcon");
            var txtName = actualCardRoot.Q<Label>("Txt_ItemName");
            var imgLock = actualCardRoot.Q<VisualElement>("Img_LockIcon");

            // 4. Verileri Ata
            if(imgIcon != null && icon != null)
                imgIcon.style.backgroundImage = new StyleBackground(icon);

            if(txtName != null)
                txtName.text = itemName;

            // 5. Kilit durumunu kontrol et
            bool isUnlocked = _userDataManager.IsItemUnlocked(itemID);

            if(!isUnlocked)
            {
                if(imgIcon != null)
                    imgIcon.style.unityBackgroundImageTintColor = new StyleColor(Color.gray);

                if(imgLock != null)
                    imgLock.style.display = DisplayStyle.Flex;
            }
            else
            {
                if(imgLock != null)
                    imgLock.style.display = DisplayStyle.None;
            }

            // 6. ASIL ROOT'u ScrollView'a ekle! 
            // (Bu işlem actualCardRoot'u TemplateContainer'dan koparıp alır, böylece aracı katman yok olur)
            parentContainer.Add(actualCardRoot);
        }

        private void HandleItemUnlocked(string unlockedItemID)
        {
            // Eğer sayfa şu an açıksa, listeyi tazele
            // (Performans için sadece o kartı bulup değiştirebilirsin ama Populate hızlı bir işlemdir)
            if(this.gameObject.activeSelf)
            {
                Debug.Log($"<color=green>[UI Sync]</color> {unlockedItemID} açıldı, liste tazeleniyor.");
                PopulateAllContainers();
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_btnBack != null) _btnBack.clicked -= OnBackClicked;

            if(_userDataManager != null)
                _userDataManager.OnItemUnlocked -= HandleItemUnlocked;
        }
    }
}
