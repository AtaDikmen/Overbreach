using Audio;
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
    public class WarLord : MonoBehaviour, IInteractable
    {
        [Header("War Table Settings")]
        [SerializeField] private Team tableTeam;

        [Header("Audio Settings")]
        [SerializeField] private float minIdleTime = 15f;
        [SerializeField] private float maxIdleTime = 30f;

        private UIManager        _uiManager;
        private EconomyManager   _economyManager;
        private MinionDB         _minionDB;
        private AudioPoolManager _audioPool;

        private float _idleTimer;
        private float _nextIdleTime;

        [Inject]
        public void Construct(UIManager uiManager, EconomyManager economyManager, MinionDB minionDB, AudioPoolManager audioPool)
        {
            _uiManager      = uiManager;
            _economyManager = economyManager;
            _minionDB       = minionDB;
            _audioPool      = audioPool;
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
            // Sadece yerel istemcide çalışır (Ağ trafiği yok)
            _idleTimer += Time.deltaTime;
            if(_idleTimer >= _nextIdleTime)
            {
                PlayIdleSound();
                ResetIdleTimer();
            }
        }

        private void ResetIdleTimer()
        {
            _idleTimer    = 0f;
            _nextIdleTime = Random.Range(minIdleTime, maxIdleTime);
        }

        private void PlayIdleSound()
        {
            _audioPool.PlayLocalSound(SoundType.WarLord_Idle, transform.position);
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
            // Etkileşime girildiğinde Idle sayacını sıfırla ki konuşma üst üste binmesin
            ResetIdleTimer();

            // Etkileşim sesini çal
            _audioPool.PlayLocalSound(SoundType.Warlord_OnInteract, transform.position);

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
                    actionBroadcaster?.RequestSpawnSpecialMinion(selectedMinion.Value);
                }
            }
        }
    }
}
