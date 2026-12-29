using System;
using Cysharp.Threading.Tasks;
using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    public class MatchManager : RealtimeComponent<MatchStateModel>
    {
        [Header("Match Settings")]
        [Tooltip("Harita turundan sonraki geri sayım (saniye).")]
        [SerializeField] private int warmupDuration = 10;

        public event Action<MatchState> OnMatchStateChanged;
        public event Action<Team>       OnGameEnded;

        public MatchState CurrentState    => model != null ? (MatchState)model.matchStateID : MatchState.Offline;
        public int        WarmupDuration  => warmupDuration;
        public float      StateElapsed    => Mathf.Max(0f, (float)(_realtime.room.time - model.stateStartTime));
        public float      WarmupElapsed   => StateElapsed;
        public float      WarmupRemaining => MapIntro.Duration + WarmupDuration - WarmupElapsed;

        private Realtime _realtime;

        // Odayı kuran kişi Host kabul ediliyor (İleride Host Migration eklenecek).
        private bool IsHost => _realtime != null && _realtime.clientID == 0;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime                       =  realtime;
            _realtime.didDisconnectFromRoom += HandleDisconnected;
        }

        protected void OnDestroy()
        {
            if(_realtime != null)
                _realtime.didDisconnectFromRoom -= HandleDisconnected;
        }

        private void HandleDisconnected(Realtime realtime)
        {
            ResetLocalState();
        }

        private void ResetLocalState()
        {
            Debug.Log("<color=red>[MatchManager]</color> Bağlantı koptu. Önceki maç verileri ve event abonelikleri temizleniyor...");
            OnMatchStateChanged = null;
            OnGameEnded         = null;
        }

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
                    currentModel.stateStartTime = _realtime.room.time;
                    currentModel.winningTeamID  = (int)Team.Neutral;
                }

                // Modele bağlandığımızda güncel durumu hemen tetikleyelim (Geç katılanlar için)
                HandleStateChangedNetworked(currentModel, currentModel.matchStateID);

                currentModel.matchStateIDDidChange += HandleStateChangedNetworked;
            }
        }

        private void HandleStateChangedNetworked(MatchStateModel currentModel, int value)
        {
            MatchState newState = (MatchState)value;
            Debug.Log($"<color=yellow>[MatchManager]</color> State Changed to: {newState}");

            OnMatchStateChanged?.Invoke(newState);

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
                    break;
                case MatchState.Warmup:
                    ProcessWarmupAsync().Forget();
                    break;
                case MatchState.InGame:
                    // Karakter inputları açılır, WaveManager minion üretmeye başlar.
                    break;
                case MatchState.EndGame:
                    PublishResultAsync(currentModel).Forget();
                    break;
            }
        }

        private async UniTaskVoid LoadGameSceneAsync()
        {
            Debug.Log("<color=yellow>Oyun sahnesi yükleniyor...</color>");

            var asyncLoad = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Game");

            // CancellationToken ile güvenli asenkron bekleyiş (Obje yok olursa task iptal olur)
            await UniTask.WaitUntil(() => asyncLoad.isDone, cancellationToken: this.GetCancellationTokenOnDestroy());

            // Normcore'un odayı yeni sahneye bağlaması ve verileri senkronize etmesi için bekleme
            await UniTask.Delay(3000, cancellationToken: this.GetCancellationTokenOnDestroy());

            if(IsHost)
            {
                ChangeState(MatchState.Syncing);
            }
        }

        private async UniTaskVoid ProcessWarmupAsync()
        {
            Debug.Log("<color=cyan>[Warmup]</color> Karakterler sahnede, geri sayım başladı...");

            if(!IsHost) return;

            await UniTask.WaitUntil(() => CurrentState != MatchState.Warmup || WarmupRemaining <= 0f,
                cancellationToken: this.GetCancellationTokenOnDestroy());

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

            // Modelin ağ üzerinden yüklenmeme ihtimaline karşı asenkron güvenlik sarmalayıcısı çağırıyoruz.
            ChangeStateSafeAsync(newState).Forget();
        }

        private async UniTaskVoid ChangeStateSafeAsync(MatchState newState)
        {
            // Edge Case: Lobiye yeniden dönüldüğünde modelin initialize olmasını frame dondurmadan bekliyoruz.
            await UniTask.WaitUntil(() => model != null, cancellationToken: this.GetCancellationTokenOnDestroy());

            model.stateStartTime = _realtime.room.time;
            model.matchStateID   = (int)newState;
        }

        private async UniTaskVoid PublishResultAsync(MatchStateModel finished)
        {
            // Normcore can deliver state before winningTeamID in the same update.
            await UniTask.NextFrame(cancellationToken: destroyCancellationToken);
            if(model == finished && CurrentState == MatchState.EndGame)
                OnGameEnded?.Invoke((Team)finished.winningTeamID);
        }

        public void EndGameNetworked(Team winningTeam)
        {
            if(!IsHost) return;
            if(CurrentState == MatchState.EndGame) return;

            EndGameSafeAsync(winningTeam).Forget();
        }

        private async UniTaskVoid EndGameSafeAsync(Team winningTeam)
        {
            await UniTask.WaitUntil(() => model != null, cancellationToken: this.GetCancellationTokenOnDestroy());

            model.winningTeamID = (int)winningTeam;
            ChangeState(MatchState.EndGame);
        }
    }
}
