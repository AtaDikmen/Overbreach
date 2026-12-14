using Character;
using Core;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using UI;
using UI.Modals;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Random = UnityEngine.Random;

namespace WarLord
{
    [RequireComponent(typeof(AudioSource))]
    public class WarLord : MonoBehaviour, IInteractable
    {
        [Header("War Table Settings")]
        [SerializeField] private Team tableTeam;

        [Header("Audio Settings")]
        [SerializeField] private float minIdleTime = 15f;
        [SerializeField] private float maxIdleTime = 30f;

        private UIManager              _uiManager;
        private EconomyManager         _economyManager;
        private MinionDB               _minionDB;
        private Audio.AudioPoolManager _audioPool;

        private AudioSource _voiceSource;
        private float       _idleTimer;
        private float       _nextIdleTime;

        [Inject]
        public void Construct(UIManager uiManager, EconomyManager economyManager, MinionDB minionDB, Audio.AudioPoolManager audioPool)
        {
            _uiManager      = uiManager;
            _economyManager = economyManager;
            _minionDB       = minionDB;
            _audioPool      = audioPool;
        }

        private void Awake()
        {
            _voiceSource = GetComponent<AudioSource>();

            // 3D Ses ayarları: Sadece WarLord'un yanına yaklaşanlar duyabilsin
            _voiceSource.spatialBlend = 1f;
            _voiceSource.rolloffMode  = AudioRolloffMode.Linear;
            _voiceSource.minDistance  = 5f;
            _voiceSource.maxDistance  = 20f;
            _voiceSource.playOnAwake  = false;
        }

        private void Start()
        {
            var scope = LifetimeScope.Find<GameLifetimeScope>();
            if(scope != null)
                scope.Container.Inject(this);
            else
                Debug.LogError("[WarLord] GameLifetimeScope bulunamadı!");

            ResetIdleTimer();
        }

        private void Update()
        {
            _idleTimer += Time.deltaTime;
            if(_idleTimer >= _nextIdleTime)
            {
                PlayVoice(SoundType.WarLord_Idle);
                ResetIdleTimer();
            }
        }

        private void ResetIdleTimer()
        {
            _idleTimer    = 0f;
            _nextIdleTime = Random.Range(minIdleTime, maxIdleTime);
        }

        private void PlayVoice(SoundType type)
        {
            _voiceSource.Stop();

            var clip = _audioPool.GetClipFromType(type);
            if(clip != null)
            {
                _voiceSource.clip = clip;
                _voiceSource.Play();
            }
        }

        // --- IInteractable Implementation ---
        public string    GetInteractionPrompt() => "Savaş Lordu (E)";
        public Transform GetTransform()         => transform;

        public bool CanInteract(Team playerTeam)
        {
            return playerTeam == tableTeam;
        }

        public void Interact(CharacterCore instigator)
        {
            ResetIdleTimer();

            //PlayVoice(SoundType.Warlord_OnInteract);

            OpenWarLordModalAsync(instigator).Forget();
        }

        private async UniTaskVoid OpenWarLordModalAsync(CharacterCore instigator)
        {
            if(_uiManager == null || _economyManager == null) return;

            var modal = _uiManager.GetModal<WarLordModal>(UIModalType.WarLord);
            if(modal != null)
            {
                var selectedMinion = await modal.ShowAndAwaitSelectionAsync(_economyManager, instigator.PlayerTeam, _minionDB);

                if(selectedMinion.HasValue)
                {
                    var actionBroadcaster = instigator.GetComponent<PlayerActionBroadcaster>();
                    var order             = selectedMinion.Value;
                    actionBroadcaster?.RequestSpawnSpecialMinion(order.Type, order.Lane, order.NextWave);
                }
            }
        }
    }
}
