using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using Enums;
using Core.Data;

namespace AI
{
    public class MinionVoiceController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MinionAICore core;

        private MinionSFXProfile        _sfx;
        private CancellationTokenSource _voiceCts;
        private bool                    _isInitialized = false;
        private bool                    _deathPlayed;

        private void Awake()
        {
            if(core == null)
                Debug.LogError("[MinionVoiceController] AI Core NULL");
        }

        private void OnEnable() => TryInitialize();
        private void Start()    => TryInitialize();

        private void TryInitialize()
        {
            if(_isInitialized || core == null || core.MinionSync == null || !core.MinionSync.IsActive ||
               core.MinionCombat == null || core.AudioPool == null) return;
            _sfx = core.MinionCombat.Data?.SFXProfile;
            if(_sfx == null) return;
            _isInitialized = true;

            // Spawn sesini hemen patlat
            if(_sfx.SpawnSound != SoundType.None)
                core.AudioPool.PlayLocalSound(_sfx.SpawnSound, transform.position);

            // Rastgele mırıldanma döngüsünü başlat
            StartAmbienceLoop();
        }

        private void StartAmbienceLoop()
        {
            CleanUpCts();

            _voiceCts = new CancellationTokenSource();
            RandomVoiceRoutine(_voiceCts.Token).Forget();
        }

        private async UniTaskVoid RandomVoiceRoutine(CancellationToken token)
        {
            if(_sfx.VoiceAmbience == SoundType.None) return;

            while(!token.IsCancellationRequested)
            {
                float delay = Random.Range(_sfx.MinVoiceInterval, _sfx.MaxVoiceInterval);

                bool isCanceled = await UniTask.Delay(System.TimeSpan.FromSeconds(delay), cancellationToken: token).SuppressCancellationThrow();

                if(isCanceled) return;

                if(core.MinionSync.IsActive && core.MinionSync.CurrentStateEnum != MinionStateEnum.Dead)
                    core.AudioPool.PlayLocalSound(_sfx.VoiceAmbience, transform.position);
            }
        }

        private void OnDisable()
        {
            CleanUpCts();
            _deathPlayed   = false;
            _isInitialized = false;
        }

        private void CleanUpCts()
        {
            if(_voiceCts != null)
            {
                _voiceCts.Cancel();
                _voiceCts.Dispose();
                _voiceCts = null;
            }
        }

        // Animator'dan gelen talepler için yardımcı metodlar
        public void PlayAttackSfx()   => PlaySfx(_sfx?.Attack ?? SoundType.None);
        public void PlayFootstepSfx() => PlaySfx(_sfx?.Footstep ?? SoundType.None);
        public void PlayDeathSfx()
        {
            if(_deathPlayed || !_isInitialized) return;
            _deathPlayed = true;
            PlaySfx(_sfx.DeathSound);
        }

        private void PlaySfx(SoundType type)
        {
            if(!_isInitialized || type == SoundType.None) return;
            core.AudioPool.PlayLocalSound(type, transform.position);
        }
    }
}
