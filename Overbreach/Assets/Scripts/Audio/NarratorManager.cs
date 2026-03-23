using System;
using System.Collections.Generic;
using System.Threading;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using UI;
using UI.PopUps;
using UnityEngine;
using VContainer;

namespace Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class NarratorManager : MonoBehaviour
    {
        [SerializeField] private float defaultCooldown = 8f; // Aynı sesin arka arkaya çalma engeli

        [Header("Subtitles")]
        [SerializeField] private List<NarratorSubtitleData> subtitleDatabase;

        private AudioSource      _audioSource;
        private AudioPoolManager _audioPool;
        private UIManager        _uiManager;

        private readonly Queue<SoundType>                _announcementQueue = new Queue<SoundType>();
        private readonly Dictionary<SoundType, float>    _lastPlayedTimes   = new Dictionary<SoundType, float>();
        private          Dictionary<SoundType, string[]> _subtitleDict      = new Dictionary<SoundType, string[]>();

        private CancellationTokenSource _queueCts;
        private bool                    _isPlayingQueue = false;

        [Inject]
        public void Construct(AudioPoolManager audioPool, UIManager uiManager)
        {
            _audioPool = audioPool;
            _uiManager = uiManager;
        }

        private void Awake()
        {
            _audioSource              = GetComponent<AudioSource>();
            _audioSource.spatialBlend = 0f; // Anlatıcı sesi her zaman 2D (Global) olmalı
            _audioSource.playOnAwake  = false;

            foreach(var data in subtitleDatabase)
                _subtitleDict[data.Type] = data.Subtitles;
        }

        private void OnDestroy()
        {
            CancelQueue();
        }

        public void QueueAnnouncement(SoundType type, bool isHighPriority = false)
        {
            if(!isHighPriority && _lastPlayedTimes.TryGetValue(type, out float lastTime))
            {
                if(Time.time - lastTime < defaultCooldown)
                {
                    Debug.Log($"[Narrator] {type} cooldown'da. İptal edildi.");
                    return;
                }
            }

            if(isHighPriority)
            {
                CancelQueue();
                _announcementQueue.Clear();
                PlaySoundAndShowUIAsync(type, new CancellationTokenSource().Token).Forget();
            }
            else
            {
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

                    // UI Animasyonunu ve sesi senkron bekle
                    await PlaySoundAndShowUIAsync(nextSound, _queueCts.Token);

                    // Sesler arasına minik bir nefes alma ve Fade-Out'un bitişini hissettirme payı (0.2s)
                    await UniTask.WaitForSeconds(0.2f, cancellationToken: _queueCts.Token);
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

        private async UniTask PlaySoundAndShowUIAsync(SoundType type, CancellationToken token)
        {
            // Hem klibi hem de rastgele seçilen index'i alıyoruz
            var (clip, index) = _audioPool.GetClipAndIndex(type);

            if(clip != null)
            {
                _audioSource.clip = clip;
                _audioSource.Play();
                _lastPlayedTimes[type] = Time.time;

                var    popUp        = _uiManager.GetPopUp<NarratorPopUp>(UIPopUpType.Narrator);
                string subtitleText = string.Empty;

                // Seçilen sesin Index numarasına karşılık gelen metni buluyoruz
                if(_subtitleDict.TryGetValue(type, out var subtitles) && index < subtitles.Length)
                    subtitleText = subtitles[index];

                if(popUp != null && !string.IsNullOrWhiteSpace(subtitleText))
                    await popUp.ShowNarratorAsync(subtitleText, clip.length).AttachExternalCancellation(token);
                else
                    await UniTask.WaitForSeconds(clip.length, cancellationToken: token);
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

            // Sesi kestiğimizde ekrandaki PopUp'ı da anında kapatalım
            _uiManager.GetPopUp<NarratorPopUp>(UIPopUpType.Narrator)?.HideImmediately();
        }
    }
}
