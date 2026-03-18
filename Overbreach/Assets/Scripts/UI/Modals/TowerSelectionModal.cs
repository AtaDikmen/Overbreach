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

        private VisualElement _modalContainer;
        private Button        _btnArcher;
        private Button        _btnMage;
        private Button        _btnBomber;
        private Button        _btnCancel;

        private UniTaskCompletionSource<TowerType?> _tcs;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _modalContainer = root.Q<VisualElement>("Modal_TowerSelection");
            _btnArcher      = root.Q<Button>("Btn_TowerArcher");
            _btnMage        = root.Q<Button>("Btn_TowerMage");
            _btnBomber      = root.Q<Button>("Btn_TowerBomber");
            _btnCancel      = root.Q<Button>("Btn_TowerCancel");

            _btnArcher.clicked += () => SelectTower(TowerType.Archer);
            _btnMage.clicked   += () => SelectTower(TowerType.Mage);
            _btnBomber.clicked += () => SelectTower(TowerType.Bomber);
            _btnCancel.clicked += CancelSelection;

            Hide();
        }

        // Oyuncu kule soketine tıkladığında GameManager veya PlayerController bu fonksiyonu await ile çağıracak
        public async UniTask<TowerType?> ShowAndAwaitSelectionAsync()
        {
            Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<TowerType?>();

            // Oyuncu butona basana kadar kodu asılı bırakır
            return await _tcs.Task;
        }

        private void SelectTower(TowerType type)
        {
            _tcs?.TrySetResult(type);
            CloseModal();
        }

        private void CancelSelection()
        {
            _tcs?.TrySetResult(null); // Null dönerse işlem iptal edilmiş demektir
            CloseModal();
        }

        private void CloseModal()
        {
            Hide();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        public override void Show() => _modalContainer.style.display = DisplayStyle.Flex;
        public override void Hide() => _modalContainer.style.display = DisplayStyle.None;
    }
}
