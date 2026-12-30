using System;
using System.Collections.Generic;
using System.Threading;
using Classes;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.Audio;
using VContainer;
using Random = UnityEngine.Random;

namespace Audio
{
    public class AudioPoolManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SoundDB soundDatabase;
        [SerializeField] private AudioMixer mainMixer;

        private Dictionary<SoundType, Queue<AudioSource>> _poolDictionary;
        private Transform                                 _rootContainer;
        private Dictionary<(SoundType, int), AudioSource> _activeLoopingSounds;

        public MusicPlayer Music { get; private set; }

        [Inject]
        public void Construct()
        {
            // Scene scopes can inject the same persistent pool more than once.
            if(_poolDictionary != null) return;
            _poolDictionary      = new Dictionary<SoundType, Queue<AudioSource>>();
            _activeLoopingSounds = new Dictionary<(SoundType, int), AudioSource>();

            var rootGo = new GameObject("--- AUDIO POOL ---");
            _rootContainer = rootGo.transform;
            DontDestroyOnLoad(rootGo);

            soundDatabase.Initialize();
            Music = gameObject.AddComponent<MusicPlayer>();
            Music.Initialize(soundDatabase);
        }

        private void Start()
        {
            LoadSavedVolumes();
        }

        public void PlayLocalSound(SoundType type, Vector3 position, int attachedEntityId = 0)
        {
            if(type == SoundType.None) return;

            var entry = soundDatabase.GetEntry(type);
            if(entry == null || entry.Clips.Length == 0) return;

            var audioSource = GetFromPool(type);
            ConfigureAudioSource(audioSource, entry);

            if(attachedEntityId != 0)
            {
                var targetTransform = EntityRegistry.GetTransform(attachedEntityId);
                if(targetTransform != null)
                {
                    audioSource.transform.SetParent(targetTransform);
                    audioSource.transform.localPosition = Vector3.zero;
                }
            }
            else
            {
                audioSource.transform.SetParent(_rootContainer);
                audioSource.transform.position = position;
            }

            audioSource.Play();

            if(entry.IsLoop)
            {
                var key = (type, attachedEntityId);
                _activeLoopingSounds[key] = audioSource;
            }
            else
            {
                // CancellationToken eklendi: Obje veya sistem yok olursa Task iptal edilir.
                ReturnToPoolDelayed(audioSource, type, audioSource.clip.length / Mathf.Max(0.01f, Mathf.Abs(audioSource.pitch)), this.GetCancellationTokenOnDestroy()).Forget();
            }
        }

        // A caller-owned source lets a timed attack cancel or seek its windup.
        public void PlayOnSource(AudioSource source, SoundType type, float elapsed)
        {
            source.Stop();
            var entry = soundDatabase.GetEntry(type);
            if(entry?.Clips == null || entry.Clips.Length == 0) return;
            ConfigureAudioSource(source, entry);
            float offset = Mathf.Max(0f, elapsed) * source.pitch;
            if(!source.clip || offset >= source.clip.length) return;
            source.time = offset;
            source.Play();
        }

        public void StopLocalSound(SoundType type, int attachedEntityId)
        {
            var key = (type, attachedEntityId);
            if(_activeLoopingSounds.TryGetValue(key, out AudioSource activeSource))
            {
                activeSource.Stop();
                activeSource.transform.SetParent(_rootContainer);
                _poolDictionary[type].Enqueue(activeSource);
                _activeLoopingSounds.Remove(key);
            }
        }

        private void ConfigureAudioSource(AudioSource source, SoundEntry entry)
        {
            source.clip = entry.Clips.Length > 1
                ? entry.Clips[Random.Range(0, entry.Clips.Length)]
                : entry.Clips[0];

            source.outputAudioMixerGroup = entry.MixerGroup;
            source.loop                  = entry.IsLoop;
            source.volume                = entry.RandomizeVolume ? Random.Range(entry.VolumeRange.x, entry.VolumeRange.y) : 1f;
            source.pitch                 = entry.RandomizePitch ? Random.Range(entry.PitchRange.x, entry.PitchRange.y) : 1f;

            if(entry.Is3D)
            {
                source.spatialBlend = 1f;
                source.minDistance  = entry.MinDistance;
                source.maxDistance  = entry.MaxDistance;
                source.rolloffMode  = AudioRolloffMode.Linear;
            }
            else
            {
                source.spatialBlend = 0f;
            }
        }

        private AudioSource GetFromPool(SoundType type)
        {
            if(!_poolDictionary.ContainsKey(type))
                _poolDictionary[type] = new Queue<AudioSource>();

            if(_poolDictionary[type].Count > 0)
            {
                var source = _poolDictionary[type].Dequeue();
                source.gameObject.SetActive(true);
                return source;
            }

            var newGo = new GameObject($"AudioSource_{type}");
            newGo.transform.SetParent(_rootContainer);
            return newGo.AddComponent<AudioSource>();
        }

        private async UniTaskVoid ReturnToPoolDelayed(AudioSource source, SoundType type, float duration, CancellationToken token)
        {
            // SuppressCancellationThrow ile iptal durumunda hata fırlatmasını engelliyoruz.
            bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token).SuppressCancellationThrow();

            if(isCanceled || source == null || source.gameObject == null) return;

            source.Stop();
            source.gameObject.SetActive(false);
            source.transform.SetParent(_rootContainer);

            if(_poolDictionary.ContainsKey(type))
                _poolDictionary[type].Enqueue(source);
        }

        internal IReadOnlyList<AudioClip> GetClips(SoundType type)
            => soundDatabase.GetEntry(type)?.Clips ?? Array.Empty<AudioClip>();

        public AudioClip GetClipFromType(SoundType type)
        {
            var entry = soundDatabase.GetEntry(type);

            if(entry?.Clips == null || entry.Clips.Length == 0)
                return null;

            return entry.Clips.Length > 1
                ? entry.Clips[Random.Range(0, entry.Clips.Length)]
                : entry.Clips[0];
        }

        // Narrator için hem klibi hem de seçilen index'i döner.
        public (AudioClip clip, int index) GetClipAndIndex(SoundType type)
        {
            var entry = soundDatabase.GetEntry(type);
            if(entry?.Clips == null || entry.Clips.Length == 0) return (null, -1);

            int randomIndex = entry.Clips.Length > 1 ? Random.Range(0, entry.Clips.Length) : 0;
            return (entry.Clips[randomIndex], randomIndex);
        }

        // --- AUDIO SETTINGS (UI ENTEGRASYONU) ---

        /// <summary>
        /// Slider değerini (0.0001f - 1f arası) alır, Mixer'in beklediği Logaritmik dB (-80 ile 0) değerine çevirir.
        /// </summary>
        public void SetGroupVolume(string exposedParamName, float sliderValue)
        {
            if(mainMixer == null) return;

            // Slider değeri 0'a çok yakınsa sesi tamamen kapat (-80dB)
            float dB = sliderValue > 0.0001f ? Mathf.Log10(sliderValue) * 20f : -80f;
            mainMixer.SetFloat(exposedParamName, dB);
        }

        private void LoadSavedVolumes()
        {
            // Oyun açıldığında PlayerPrefs'teki kayıtlı sesleri Mixer'e uygular
            SetGroupVolume("MasterVol", PlayerPrefs.GetFloat("MasterVol", 1f));
            SetGroupVolume("SFXVol", PlayerPrefs.GetFloat("SFXVol", 1f));
            SetGroupVolume("UIVol", PlayerPrefs.GetFloat("UIVol", 1f));
            SetGroupVolume("MusicVol", PlayerPrefs.GetFloat("MusicVol", 1f));
            SetGroupVolume("AmbienceVol", PlayerPrefs.GetFloat("AmbienceVol", 1f));
            SetGroupVolume("VoiceChatVol", PlayerPrefs.GetFloat("VoiceChatVol", 1f));
            SetGroupVolume("NarratorVol", PlayerPrefs.GetFloat("NarratorVol", 1f));
        }
    }
}
