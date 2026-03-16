using System;
using Cysharp.Threading.Tasks;
using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;

namespace Core.Managers
{
    public class MatchManager : RealtimeComponent<MatchStateModel>
    {
        [Header("Match Settings")]
        [Tooltip("Warmup state'inde oyunun başlaması için beklenecek saniye.")]
        [SerializeField] private int warmupDuration = 10;

        public event Action<MatchState> OnMatchStateChanged;
        public event Action<Team>       OnGameEnded;

        public MatchState CurrentState => model != null ? (MatchState)model.matchStateID : MatchState.Offline;

        public int WarmupDuration => warmupDuration;

        // Odayı kuran kişi Host kabul ediliyor (Geçici çözümün).
        private bool IsHost => realtime.clientID == 0;

        protected override void OnRealtimeModelReplaced(MatchStateModel previousModel, MatchStateModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.matchStateIDDidChange -= HandleStateChangedNetworked;
            }

            if(currentModel != null)
            {
                // Odaya ilk giren kişi (Host) state'i Lobby yapar
                if(currentModel.isFreshModel && IsHost)
                {
                    currentModel.matchStateID   = (int)MatchState.Lobby;
                    currentModel.stateStartTime = (float)realtime.room.time;
                    currentModel.winningTeamID  = (int)Team.Neutral;
                }

                // Modele bağlandığımızda güncel durumu hemen tetikleyelim (Geç katılanlar için)
                HandleStateChangedNetworked(currentModel, currentModel.matchStateID);

                currentModel.matchStateIDDidChange += HandleStateChangedNetworked;
            }
        }

        private void HandleStateChangedNetworked(MatchStateModel model, int value)
        {
            MatchState newState = (MatchState)value;
            Debug.Log($"<color=yellow>[MatchManager]</color> State Changed to: {newState}");

            OnMatchStateChanged?.Invoke(newState);

            // Durumlara göre lokal (her client için) yapılacak işlemler
            switch(newState)
            {
                case MatchState.Lobby:
                    // Lobi UI'ı açılır, class/takım seçim ekranı devreye girer.
                    break;
                case MatchState.Loading:
                    LoadGameSceneAsync().Forget();
                    break;
                case MatchState.Syncing:
                    // Sahne yüklendikten sonra herkes karakterini Instantiate eder.
                    // İşlemi biten oyuncu sunucuya "Ben hazırım (ReadyForGame)" sinyali gönderir.
                    break;
                case MatchState.Warmup:
                    ProcessWarmupAsync().Forget();
                    break;
                case MatchState.InGame:
                    // Karakter inputları açılır, WaveManager minion üretmeye başlar.
                    break;
                case MatchState.EndGame:
                    OnGameEnded?.Invoke((Team)model.winningTeamID);
                    break;
            }
        }

        private async UniTaskVoid LoadGameSceneAsync()
        {
            Debug.Log("<color=yellow>Oyun sahnesi yükleniyor...</color>");

            var asyncLoad = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Game");

            await UniTask.WaitUntil(() => asyncLoad.isDone);

            // Normcore'un odayı yeni sahneye bağlaması ve verileri senkronize etmesi için kısa bir bekleme süresi ver.
            await UniTask.Delay(3000);

            // Sahne yüklendikten sonra State'i Syncing'e (Herkesin kendi karakterini ürettiği state'e) geçir
            if(IsHost)
                ChangeState(MatchState.Syncing);
        }

        private async UniTaskVoid ProcessWarmupAsync()
        {
            Debug.Log("<color=cyan>[Warmup]</color> Karakterler sahnede, 10 saniye geri sayım başladı...");

            // Burada UI UIManager üzerinden herkese geri sayım gösterilecek

            if(!IsHost) return;

            // Sadece Host süreyi sayar
            await UniTask.Delay(TimeSpan.FromSeconds(WarmupDuration));

            // Eğer oyun hala Warmup'taysa InGame'e geçir
            if(CurrentState == MatchState.Warmup)
            {
                ChangeState(MatchState.InGame);
            }
        }

        // --- SADECE HOST'UN ÇAĞIRABİLECEĞİ METOTLAR ---

        public void ChangeState(MatchState newState)
        {
            if(!IsHost)
            {
                Debug.LogWarning("Sadece Host Match State'i değiştirebilir!");
                return;
            }

            model.matchStateID   = (int)newState;
            model.stateStartTime = (float)realtime.room.time;
        }

        public void EndGameNetworked(Team winningTeam)
        {
            if(!IsHost) return;
            if(CurrentState == MatchState.EndGame) return;

            model.winningTeamID = (int)winningTeam;
            ChangeState(MatchState.EndGame);
        }
    }
}
