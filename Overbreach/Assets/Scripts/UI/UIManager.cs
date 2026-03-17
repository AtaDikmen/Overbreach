using System.Threading;
using Character;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using Normal.Realtime;
using TMPro;
using TowerSystem;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;

namespace UI
{
    public class UIManager : MonoBehaviour, IUIService
    {
        [Header("Managed Panels")]
        [SerializeField] private PlayerHUD playerHUD;
        [SerializeField] private TowerSelectionUI towerSelectionPanel;

        [Header("Match UI")]
        [SerializeField] private TextMeshProUGUI countdownText;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private GameObject losePanel;
        [SerializeField] private Button     returnToMenuButtonWin;
        [SerializeField] private Button     returnToMenuButtonLose;

        private GameManager             _gameManager;
        private MatchManager            _matchManager;
        private EconomyManager          _economyManager;
        private Realtime                _realtime;
        private Team                    _localPlayerTeam = Team.Neutral;
        private CancellationTokenSource _countdownCts;

        [Inject]
        public void Construct(GameManager gameManager, MatchManager matchManager, Realtime realtime, EconomyManager economyManager)
        {
            _gameManager    = gameManager;
            _matchManager   = matchManager;
            _realtime       = realtime;
            _economyManager = economyManager;
        }

        private void Start()
        {
            HideHUD();
            HideTowerSelection();

            if(countdownText != null) countdownText.gameObject.SetActive(false);
            if(winPanel != null) winPanel.SetActive(false);
            if(losePanel != null) losePanel.SetActive(false);

            if(returnToMenuButtonWin != null) returnToMenuButtonWin.onClick.AddListener(ReturnToMainMenu);
            if(returnToMenuButtonLose != null) returnToMenuButtonLose.onClick.AddListener(ReturnToMainMenu);

            if(_gameManager != null)
                _gameManager.OnLocalPlayerSpawned += HandleLocalPlayerSpawned;

            if(_matchManager != null)
            {
                _matchManager.OnMatchStateChanged += HandleMatchStateChanged;
                _matchManager.OnGameEnded         += HandleGameEnded;
            }
        }

        private void OnDestroy()
        {
            if(_gameManager != null)
                _gameManager.OnLocalPlayerSpawned -= HandleLocalPlayerSpawned;

            if(_matchManager != null)
            {
                _matchManager.OnMatchStateChanged -= HandleMatchStateChanged;
                _matchManager.OnGameEnded         -= HandleGameEnded;
            }

            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
        }

        private void HandleLocalPlayerSpawned(CharacterCore localCharacterCore)
        {
            _localPlayerTeam = localCharacterCore.PlayerTeam;
            ShowHUD(localCharacterCore);
        }

        private void HandleMatchStateChanged(MatchState newState)
        {
            if(newState == MatchState.Warmup)
                ShowCountdown(_matchManager.WarmupDuration);
        }

        private void HandleGameEnded(Team winningTeam)
        {
            ShowGameEndPanel(winningTeam, _localPlayerTeam);
        }

        // --- IUIService Metotları ---

        public void ShowHUD(CharacterCore localCharacterCore)
        {
            if(playerHUD != null) playerHUD.Initialize(localCharacterCore, _economyManager);
        }

        public void HideHUD()
        {
            if(playerHUD != null) playerHUD.SetVisible(false);
        }

        public void ShowTowerSelection(TowerSocket targetSocket, CharacterCore instigator)
        {
            if(towerSelectionPanel != null)
            {
                towerSelectionPanel.Initialize(targetSocket, instigator, this);
                towerSelectionPanel.SetVisible(true);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }

        public void HideTowerSelection()
        {
            if(towerSelectionPanel != null) towerSelectionPanel.SetVisible(false);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
        public void ShowCountdown(int seconds)
        {
            if(countdownText == null) return;

            _countdownCts?.Cancel();
            _countdownCts = new CancellationTokenSource();

            CountdownRoutineAsync(seconds, _countdownCts.Token).Forget();
        }

        private async UniTaskVoid CountdownRoutineAsync(int seconds, CancellationToken token)
        {
            countdownText.gameObject.SetActive(true);

            for(int i = seconds; i > 0; i--)
            {
                countdownText.text = i.ToString();
                await UniTask.Delay(1000, cancellationToken: token);
            }

            countdownText.text = "GAME HAS STARTED!";
            await UniTask.Delay(1000, cancellationToken: token);
            countdownText.gameObject.SetActive(false);
        }

        public void ShowGameEndPanel(Team winningTeam, Team playerTeam)
        {
            HideHUD();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            if(playerTeam == winningTeam)
                winPanel.SetActive(true);
            else
                losePanel.SetActive(true);
        }

        private void ReturnToMainMenu()
        {
            Debug.Log("<color=cyan>[UIManager]</color> Ana menüye dönülüyor, bağlantı kesiliyor...");

            if(_realtime != null && _realtime.connected)
                _realtime.Disconnect();

            SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}
