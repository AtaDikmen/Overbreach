using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace UI
{
    public class UIManager : MonoBehaviour
    {
        [Header("UI Collections")]
        [SerializeField] private List<UIPage> registeredPages;
        [SerializeField] private List<UIModal> registeredModals;
        [SerializeField] private List<UIPopUp> registeredPopUps;

        // --- Otomatik kayıt için ---
        public IReadOnlyList<UIPage>  RegisteredPages  => registeredPages;
        public IReadOnlyList<UIModal> RegisteredModals => registeredModals;
        public IReadOnlyList<UIPopUp> RegisteredPopUps => registeredPopUps;

        private Dictionary<UIPageType, UIPage>   _pageDict  = new();
        private Dictionary<UIModalType, UIModal> _modalDict = new();
        private Dictionary<UIPopUpType, UIPopUp> _popUpDict = new();

        private UIPage _currentPage;
        public MenuStage Stage { get; private set; }

        private Stack<UIPageType> _pageHistory = new Stack<UIPageType>();

        private void Awake()
        {
            Stage = GetComponent<MenuStage>();
            foreach(var page in registeredPages)
            {
                _pageDict.Add(page.PageType, page);
                page.Hide();
            }

            foreach(var modal in registeredModals)
            {
                _modalDict.Add(modal.ModalType, modal);
                modal.Hide();
            }

            foreach(var popUp in registeredPopUps)
            {
                _popUpDict.Add(popUp.PopUpType, popUp);
            }
        }

        // --- PAGE (SAYFA) YÖNETİMİ ---
        public void OpenPage(UIPageType pageType)
        {
            if(!_pageDict.ContainsKey(pageType))
            {
                Debug.LogError($"[UIManager] {pageType} bulunamadı!");
                return;
            }

            // Mevcut bir sayfa varsa ve açılmak istenen sayfadan farklıysa, Stack'e ekle
            if(_currentPage != null && _currentPage.PageType != pageType)
                _pageHistory.Push(_currentPage.PageType);

            SwitchToPage(pageType);
        }

        /// <summary>
        /// Stack'teki bir önceki sayfaya döner. Sol üstteki Back butonu buna bağlanmalıdır.
        /// </summary>
        public void GoBack()
        {
            if(_pageHistory.Count > 0)
            {
                var previousPageType = _pageHistory.Pop();
                SwitchToPage(previousPageType);
            }
            else
            {
                Debug.LogWarning("[UIManager] Geri dönülecek bir sayfa yok. (Stack boş)");
            }
        }

        /// <summary>
        /// Sadece sayfayı değiştirir, History Stack'ine dokunmaz.
        /// </summary>
        private void SwitchToPage(UIPageType pageType)
        {
            _currentPage?.Hide();
            _currentPage = _pageDict[pageType];
            Stage?.Open(pageType);
            _currentPage.Show();
        }

        public void ClearHistory() => _pageHistory.Clear();

        public T GetPage<T>(UIPageType pageType) where T : UIPage
        {
            return _pageDict.TryGetValue(pageType, out var page) ? page as T : null;
        }

        // --- MODAL YÖNETİMİ ---
        public void OpenModal(UIModalType modalType)
        {
            if(_modalDict.TryGetValue(modalType, out var modal)) modal.Show();
        }

        public void CloseModal(UIModalType modalType)
        {
            if(_modalDict.TryGetValue(modalType, out var modal)) modal.Hide();
        }

        public T GetModal<T>(UIModalType modalType) where T : UIModal
        {
            return _modalDict.TryGetValue(modalType, out var modal) ? modal as T : null;
        }

        // --- POPUP YÖNETİMİ ---
        public void OpenPopUp(UIPopUpType popUpType)
        {
            if(_popUpDict.TryGetValue(popUpType, out var popUp)) popUp.Show();
        }

        public void ClosePopUp(UIPopUpType popUpType)
        {
            if(_popUpDict.TryGetValue(popUpType, out var popUp)) popUp.Hide();
        }

        public T GetPopUp<T>(UIPopUpType popUpType) where T : UIPopUp
        {
            return _popUpDict.TryGetValue(popUpType, out var popUp) ? popUp as T : null;
        }
    }
}
