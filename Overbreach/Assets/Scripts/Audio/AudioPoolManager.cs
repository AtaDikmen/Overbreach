using System;
using System.Collections.Generic;
using Classes;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using VContainer;
using Random = UnityEngine.Random;

namespace Audio
{
    public class AudioPoolManager : MonoBehaviour
    {
        [SerializeField] private SoundDB soundDatabase;

        private Dictionary<SoundType, Queue<AudioSource>> _poolDictionary;
        private Transform                                 _rootContainer;

        // Loop olan sesleri takip etmek için (SoundType ve EntityID'ye göre)
        private Dictionary<(SoundType, int), AudioSource> _activeLoopingSounds;

        [Inject]
        public void Construct()
        {
            _poolDictionary      = new Dictionary<SoundType, Queue<AudioSource>>();
            _activeLoopingSounds = new Dictionary<(SoundType, int), AudioSource>();

            var rootGo = new GameObject("--- AUDIO POOL ---");
            _rootContainer = rootGo.transform;
            DontDestroyOnLoad(rootGo);

            soundDatabase.Initialize();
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
                // EntityRegistry senin projenin obje takip sistemi varsayımıyla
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
                // AudioClip uzunluğu kadar bekle ve havuza iade et
                ReturnToPoolDelayed(audioSource, type, audioSource.clip.length).Forget();
            }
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
            // Rastgele Clip Seçimi
            source.clip = entry.Clips.Length > 1
                ? entry.Clips[Random.Range(0, entry.Clips.Length)]
                : entry.Clips[0];

            source.outputAudioMixerGroup = entry.MixerGroup;
            source.loop                  = entry.IsLoop;

            source.volume = entry.RandomizeVolume ? Random.Range(entry.VolumeRange.x, entry.VolumeRange.y) : 1f;
            source.pitch  = entry.RandomizePitch ? Random.Range(entry.PitchRange.x, entry.PitchRange.y) : 1f;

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

            // Havuz boşsa yeni yarat
            var newGo = new GameObject($"AudioSource_{type}");
            newGo.transform.SetParent(_rootContainer);
            return newGo.AddComponent<AudioSource>();
        }

        private async UniTaskVoid ReturnToPoolDelayed(AudioSource source, SoundType type, float duration)
        {
            // CancellationToken eklenebilir ancak ses bitiminde kapanacağı için UniTask.Delay genelde yeterlidir.
            await UniTask.Delay(TimeSpan.FromSeconds(duration));

            if(source == null || source.gameObject == null) return;

            source.Stop();
            source.gameObject.SetActive(false);
            source.transform.SetParent(_rootContainer);

            if(_poolDictionary.ContainsKey(type))
                _poolDictionary[type].Enqueue(source);
        }
    }
}
