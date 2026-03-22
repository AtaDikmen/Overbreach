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

        private Dictionary<UIPageType, UIPage>   _pageDict  = new();
        private Dictionary<UIModalType, UIModal> _modalDict = new();
        private Dictionary<UIPopUpType, UIPopUp> _popUpDict = new();

        private UIPage _currentPage;

        private void Awake()
        {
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

            _currentPage?.Hide();
            _currentPage = _pageDict[pageType];
            _currentPage.Show();
        }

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
