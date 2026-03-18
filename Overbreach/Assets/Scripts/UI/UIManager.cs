using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace UI
{
    public class UIManager : MonoBehaviour
    {
        // Inspector'dan listeleri atayacağız
        [Header("UI Collections")]
        [SerializeField] private List<UIPage> registeredPages;
        [SerializeField] private List<UIModal> registeredModals;

        // Kod içinde hızlı erişim için Dictionary kullanıyoruz (O(1) arama hızı)
        private Dictionary<UIPageType, UIPage>   _pageDict  = new();
        private Dictionary<UIModalType, UIModal> _modalDict = new();

        private UIPage _currentPage;

        private void Awake()
        {
            // Listeleri Dictionary'e çevir ve başlangıçta hepsini gizle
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
        }

        // --- PAGE (SAYFA) YÖNETİMİ ---

        public void OpenPage(UIPageType pageType)
        {
            if(!_pageDict.ContainsKey(pageType))
            {
                Debug.LogError($"[UIManager] {pageType} bulunamadı! Inspector'da listeye eklendiğinden emin ol.");
                return;
            }

            // Mevcut sayfayı kapat
            _currentPage?.Hide();

            // Yeni sayfayı aç
            _currentPage = _pageDict[pageType];
            _currentPage.Show();
        }

        // İsteyen sistemler (örneğin IUIService implementasyonu) spesifik bir sayfayı çekip içindeki metotları tetikleyebilir
        public T GetPage<T>(UIPageType pageType) where T : UIPage
        {
            if(_pageDict.TryGetValue(pageType, out var page))
                return page as T;
            return null;
        }

        // --- MODAL YÖNETİMİ ---

        public void OpenModal(UIModalType modalType)
        {
            if(_modalDict.TryGetValue(modalType, out var modal))
            {
                modal.Show();
            }
        }

        public void CloseModal(UIModalType modalType)
        {
            if(_modalDict.TryGetValue(modalType, out var modal))
            {
                modal.Hide();
            }
        }

        public T GetModal<T>(UIModalType modalType) where T : UIModal
        {
            if(_modalDict.TryGetValue(modalType, out var modal))
                return modal as T;
            return null;
        }
    }
}
