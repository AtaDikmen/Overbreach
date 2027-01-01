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

        public   MatchState      CurrentState    => model != null ? (MatchState)model.matchStateID : MatchState.Offline;
        internal MatchStateModel State           => model;
        public   int             WarmupDuration  => warmupDuration;
        public   float           StateElapsed    => Mathf.Max(0f, (float)(_realtime.room.time - model.stateStartTime));
        public   float           WarmupElapsed   => StateElapsed;
        public   float           WarmupRemaining => MapIntro.Duration + WarmupDuration - WarmupElapsed;

        private Realtime _realtime;

        private  bool         IsHost => MatchAuthorityManager.IsHost(_realtime);
        private  bool         _sceneReady;
        private  LobbyManager _lobby;
        internal void         ResumeScene() => LoadGameSceneAsync().Forget();
        internal bool SimulationReady(int leader) =>
            leader >= 0 && model != null && model.simulationOwnerPlusOne == leader + 1;
        internal bool CanSimulate => IsHost && SimulationReady(_realtime.clientID);

        private void Update()
        {
            if(!IsHost || model == null) return;
            switch(CurrentState)
            {
                case MatchState.Offline:
                    model.winningTeamID = (int)Team.Neutral;
                    ChangeState(MatchState.Lobby);
                    break;
                case MatchState.Loading when _sceneReady && (_lobby.AllReadyForSimulation(false) || StateElapsed > 30f):
                    ChangeState(MatchState.Syncing);
                    break;
                case MatchState.Warmup when CanSimulate && WarmupRemaining <= 0f:
                    ChangeState(MatchState.InGame);
                    break;
            }
        }

        [Inject]
        public void Construct(Realtime realtime)
        {
            if(_realtime) _realtime.didDisconnectFromRoom -= HandleDisconnected;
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
                _sceneReady = false;

                // A snapshot of an active room is not permission to load it. LobbyManager admits returnees.
                if(currentModel.matchStateID == (int)MatchState.Lobby)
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
                    // Update also advances a countdown inherited from another client.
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

            _lobby = FindAnyObjectByType<LobbyManager>();
            var loading   = model;
            var asyncLoad = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Game");

            // CancellationToken ile güvenli asenkron bekleyiş (Obje yok olursa task iptal olur)
            await UniTask.WaitUntil(() => asyncLoad.isDone, cancellationToken: this.GetCancellationTokenOnDestroy());

            if(model != loading || !_realtime.connected) return;
            _lobby.MarkLoaded();
            _sceneReady = true;
        }

        // --- SADECE HOST'UN ÇAĞIRABİLECEĞİ METOTLAR ---

        public void ChangeState(MatchState newState)
        {
            if(!IsHost)
            {
                Debug.LogWarning("Sadece Host Match State'i değiştirebilir!");
                return;
            }

            if(model == null || CurrentState == newState) return;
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
            if(!IsHost || model == null || CurrentState == MatchState.EndGame) return;
            model.winningTeamID = (int)winningTeam;
            ChangeState(MatchState.EndGame);
        }
    }
}
