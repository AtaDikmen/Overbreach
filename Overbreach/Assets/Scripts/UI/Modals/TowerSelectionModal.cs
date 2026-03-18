using System.Collections.Generic;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace UI.Modals
{
    public class TowerSelectionModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.TowerSelection;

        [Header("Tower Database")]
        [SerializeField] private List<TowerData> availableTowers;

        private VisualElement       _modalRoot;
        private Button              _btnBuild;
        private Button              _btnCancel;
        private List<VisualElement> _towerCards = new List<VisualElement>();

        private UniTaskCompletionSource<TowerType?> _tcs;

        private TowerType? _selectedTowerType = null;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _modalRoot = root.Q<VisualElement>("Root");
            _btnBuild  = root.Q<Button>("Btn_TowerBuild");
            _btnCancel = root.Q<Button>("Btn_TowerCancel");

            _btnBuild.clicked  += OnBuildClicked;
            _btnCancel.clicked += OnCancelClicked;

            _towerCards = root.Query<VisualElement>("Card_Tower").ToList();
            for(int i = 0; i < _towerCards.Count; i++)
            {
                if(i < availableTowers.Count)
                {
                    SetupTowerCard(_towerCards[i], availableTowers[i], (TowerType)(i + 1));
                }
            }

            Hide();
        }

        private void SetupTowerCard(VisualElement card, TowerData data, TowerType type)
        {
            // Kart içindeki elemanları bul
            var iconRoot = card.Q<VisualElement>("Img_TowerIcon");
            var nameLbl  = card.Q<Label>("Txt_TowerName");
            var priceLbl = card.Q<Label>("Txt_TowerPrice");
            var descLbl  = card.Q<Label>("Txt_TowerDesc");

            // Verileri ata (Level 1 verisini çekiyoruz)
            if(data.Icon != null) iconRoot.style.backgroundImage = new StyleBackground(data.Icon);
            nameLbl.text = data.TowerName;
            descLbl.text = data.Description;

            var lvl1Data                       = data.GetLevelData(1);
            if(lvl1Data != null) priceLbl.text = $"{lvl1Data.Cost} Gold";

            // Karta tıklanma event'i ekle
            card.RegisterCallback<ClickEvent>(ev => OnCardClicked(card, type));
        }

        // Oyuncu kule soketine tıkladığında GameManager veya PlayerController bu fonksiyonu await ile çağıracak
        public async UniTask<TowerType?> ShowAndAwaitSelectionAsync()
        {
            DeselectAllCards();
            _selectedTowerType = null;
            UpdateBuildButtonState();

            Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<TowerType?>();
            return await _tcs.Task;
        }

        private void OnCardClicked(VisualElement clickedCard, TowerType type)
        {
            DeselectAllCards();

            // Tıklanan kartı sarı/seçili yap
            clickedCard.style.borderTopColor    = new StyleColor(Color.yellow);
            clickedCard.style.borderBottomColor = new StyleColor(Color.yellow);
            clickedCard.style.borderLeftColor   = new StyleColor(Color.yellow);
            clickedCard.style.borderRightColor  = new StyleColor(Color.yellow);

            _selectedTowerType = type;
            UpdateBuildButtonState();
        }

        private void DeselectAllCards()
        {
            // Tüm kartların çerçevesini tekrar gri/siyah yap
            foreach(var card in _towerCards)
            {
                card.style.borderTopColor    = new StyleColor(Color.gray);
                card.style.borderBottomColor = new StyleColor(Color.gray);
                card.style.borderLeftColor   = new StyleColor(Color.gray);
                card.style.borderRightColor  = new StyleColor(Color.gray);
            }
        }

        private void UpdateBuildButtonState()
        {
            if(_selectedTowerType.HasValue)
            {
                // Bir kule seçildiyse Build butonu aktif
                _btnBuild.SetEnabled(true);
                _btnBuild.style.opacity = 1f;
            }
            else
            {
                // Seçili kule yoksa buton deaktif ve yarı saydam
                _btnBuild.SetEnabled(false);
                _btnBuild.style.opacity = 0.5f;
            }
        }

        private void OnBuildClicked()
        {
            if(_selectedTowerType.HasValue)
            {
                _tcs?.TrySetResult(_selectedTowerType.Value);
                CloseModal();
            }
        }

        private void OnCancelClicked()
        {
            _tcs?.TrySetResult(null);
            CloseModal();
        }

        private void CloseModal()
        {
            Hide();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        public override void Show() => _modalRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _modalRoot.style.display = DisplayStyle.None;
    }
}
