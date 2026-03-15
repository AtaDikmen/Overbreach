using Normal.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace UI
{
    public class MainMenuUI : MonoBehaviour
    {
        [Header("UI Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject lobbyPanel; // Bağlanınca açılacak panel

        [Header("Input Fields")]
        [SerializeField] private TMP_InputField playerNameInput;
        [SerializeField] private TMP_InputField roomNameInput;

        [Header("Testing")]
        [SerializeField] private Toggle offlineModeToggle;

        private Realtime _realtime;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            // Eğer daha önceden kaydedilmiş bir isim varsa Input field'a otomatik yaz
            playerNameInput.text = PlayerPrefs.GetString("PlayerName", "Player_" + Random.Range(100, 999));

            mainMenuPanel.SetActive(true);
            lobbyPanel.SetActive(false);

            _realtime.didConnectToRoom += OnConnectedToRoom;
        }

        private void OnDestroy()
        {
            if(_realtime != null)
                _realtime.didConnectToRoom -= OnConnectedToRoom;
        }

        public void ConnectToRoom()
        {
            if(string.IsNullOrEmpty(playerNameInput.text) || string.IsNullOrEmpty(roomNameInput.text))
                return;

            // İsmi cihaza kaydet (LobbyManager buradan okuyacak)
            PlayerPrefs.SetString("PlayerName", playerNameInput.text);
            PlayerPrefs.Save();


            if(offlineModeToggle != null && offlineModeToggle.isOn)
            {
                Debug.Log($"<color=cyan>[MainMenu]</color> {playerNameInput.text} olarak ÇEVRİMDIŞI (Offline) odaya bağlanılıyor. Kota gitmiyor!");
                _realtime.Connect(roomNameInput.text, new Room.ConnectOptions { offlineMode = true });
            }
            else
            {
                Debug.Log($"<color=yellow>[MainMenu]</color> {playerNameInput.text} olarak {roomNameInput.text} odasına ONLINE bağlanılıyor...");
                _realtime.Connect(roomNameInput.text);
            }
        }

        private void OnConnectedToRoom(Realtime realtime)
        {
            // Odaya girildi, Ana Menüyü kapat, Lobi ekranını aç
            mainMenuPanel.SetActive(false);
            lobbyPanel.SetActive(true);
        }
    }
}
