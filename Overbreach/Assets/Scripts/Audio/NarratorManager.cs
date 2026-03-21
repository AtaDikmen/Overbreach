using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using VContainer;

namespace Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class NarratorManager : MonoBehaviour
    {
        [SerializeField] private float defaultCooldown = 8f; // Aynı sesin arka arkaya çalma engeli

        private AudioSource      _audioSource;
        private AudioPoolManager _audioPool;

        private readonly Queue<SoundType>             _announcementQueue = new Queue<SoundType>();
        private readonly Dictionary<SoundType, float> _lastPlayedTimes   = new Dictionary<SoundType, float>();

        private CancellationTokenSource _queueCts;
        private bool                    _isPlayingQueue = false;

        [Inject]
        public void Construct(AudioPoolManager audioPool)
        {
            _audioPool = audioPool;
        }

        private void Awake()
        {
            _audioSource              = GetComponent<AudioSource>();
            _audioSource.spatialBlend = 0f; // Anlatıcı sesi her zaman 2D (Global) olmalı
            _audioSource.playOnAwake  = false;
        }

        private void OnDestroy()
        {
            CancelQueue();
        }

        /// <summary>
        /// Anlatıcıdan bir ses çalmasını talep eder.
        /// </summary>
        public void QueueAnnouncement(SoundType type, bool isHighPriority = false)
        {
            // Cooldown Kontrolü (Aynı sesin spamlanmasını engeller)
            if(!isHighPriority && _lastPlayedTimes.TryGetValue(type, out float lastTime))
            {
                if(Time.time - lastTime < defaultCooldown)
                {
                    Debug.Log($"[Narrator] {type} cooldown'da. İptal edildi.");
                    return; // Çok yakın zamanda çalınmış, reddet.
                }
            }

            if(isHighPriority)
            {
                // Yüksek öncelikli ses (Oyun bitişi vb.) gelirse her şeyi durdur ve hemen çal
                CancelQueue();
                _announcementQueue.Clear();
                PlaySoundImmediately(type);
            }
            else
            {
                // Normal sesleri kuyruğa ekle
                _announcementQueue.Enqueue(type);
                if(!_isPlayingQueue)
                {
                    ProcessQueueAsync().Forget();
                }
            }
        }

        private async UniTaskVoid ProcessQueueAsync()
        {
            _isPlayingQueue = true;
            _queueCts       = new CancellationTokenSource();

            try
            {
                while(_announcementQueue.Count > 0 && !_queueCts.IsCancellationRequested)
                {
                    var nextSound = _announcementQueue.Dequeue();
                    PlaySoundImmediately(nextSound);

                    // Sesin bitmesini bekle
                    if(_audioSource.clip != null)
                    {
                        // +0.2 saniye nefes alma boşluğu ekleyebiliriz
                        await UniTask.Delay(TimeSpan.FromSeconds(_audioSource.clip.length + 0.2f), cancellationToken: _queueCts.Token);
                    }
                    else
                    {
                        await UniTask.Yield(_queueCts.Token); // Hata durumunda sonsuz döngüyü önle
                    }
                }
            }
            catch(OperationCanceledException)
            {
                // Kuyruk iptal edildi (Yüksek öncelikli ses geldi)
            }
            finally
            {
                _isPlayingQueue = false;
            }
        }

        private void PlaySoundImmediately(SoundType type)
        {
            var clip = _audioPool.GetClipFromType(type);

            if(clip != null)
            {
                _audioSource.clip = clip;
                _audioSource.Play();
                _lastPlayedTimes[type] = Time.time;
            }
        }

        private void CancelQueue()
        {
            if(_queueCts != null)
            {
                _queueCts.Cancel();
                _queueCts.Dispose();
                _queueCts = null;
            }
            _audioSource.Stop();
        }
    }
}
