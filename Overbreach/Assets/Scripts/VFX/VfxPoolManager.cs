using System.Collections.Generic;
using Classes;
using Core.Managers;
using Enums;
using UnityEngine;

namespace VFX
{
    public class VfxPoolManager : MonoBehaviour
    {
        [SerializeField] private VfxDatabase vfxDatabase;

        private Dictionary<VfxType, Queue<GameObject>>           _poolDictionary  = new Dictionary<VfxType, Queue<GameObject>>();
        private Dictionary<int, Dictionary<VfxType, GameObject>> _activeEntityVfx = new Dictionary<int, Dictionary<VfxType, GameObject>>();

        private          Transform                                                _rootContainer;
        private readonly List<(GameObject instance, VfxType type, float expires)> _timed   = new(32);
        private readonly Dictionary<(int entity, VfxType type), float>            _expiry  = new();
        private readonly List<(int entity, VfxType type)>                         _expired = new();

        private void Update()
        {
            float now = Time.time;
            for(int i = _timed.Count - 1; i >= 0; i--)
            {
                var entry = _timed[i];
                if(entry.expires > now && entry.instance != null) continue;
                int last = _timed.Count - 1;
                _timed[i] = _timed[last];
                _timed.RemoveAt(last);
                Recycle(entry.type, entry.instance);
            }

            if(_expiry.Count == 0) return;
            foreach(var item in _expiry)
                if(item.Value <= now)
                    _expired.Add(item.Key);

            foreach(var key in _expired) StopVfx(key.type, key.entity);
            _expired.Clear();
        }

        private void Awake()
        {
            var rootGo = new GameObject("--- VFX POOL ---");
            _rootContainer = rootGo.transform;
            _rootContainer.SetParent(transform, true);

            if(vfxDatabase != null)
                vfxDatabase.Initialize();
            else
                Debug.LogError("[VfxPoolManager] VfxDatabase atanmamış! Lütfen Inspector'dan atayın.");
        }

        private void OnEnable()
        {
            EntityRegistry.OnEntityDied += HandleEntityDeath;
        }

        private void OnDisable()
        {
            EntityRegistry.OnEntityDied -= HandleEntityDeath;
        }

        // Entity öldüğünde ona bağlı tüm kalıcı VFX'leri anında durdurur ve Pool'a geri gönderir
        private void HandleEntityDeath(int entityId)
        {
            if(_activeEntityVfx.TryGetValue(entityId, out var entityEffects))
            {
                foreach(var kvp in entityEffects)
                {
                    _expiry.Remove((entityId, kvp.Key));
                    Recycle(kvp.Key, kvp.Value);
                }
                // Listeden tamamen temizle
                _activeEntityVfx.Remove(entityId);
            }
        }

        public void PlayVfx(VfxType type, Vector3 position, Quaternion rotation, int attachedEntityId = 0, Vector3 scale = default)
        {
            if(type == VfxType.None) return;

            var entry = vfxDatabase.GetEntry(type);
            if(entry.Prefab == null) return;

            // Sentries stay on the ground. The owner ID pairs shots with their pooled model.
            int sentryOwner = 0;
            if(type == VfxType.Sentry)
            {
                sentryOwner      = attachedEntityId;
                attachedEntityId = 0;
            }
            var targetTransform = attachedEntityId == 0 ? null : EntityRegistry.GetTransform(attachedEntityId);
            if(attachedEntityId != 0 && targetTransform == null) return;

            bool tracked = attachedEntityId != 0 && (entry.Duration <= 0 ||
                                                     type == VfxType.Status_Cold || type == VfxType.Status_Lightning ||
                                                     type is VfxType.Guard or VfxType.DivineGuard or VfxType.Intervene or VfxType.BriarSnare);
            if(tracked)
            {
                if(!EntityRegistry.IsAlive(attachedEntityId)) return;
                if(entry.Duration > 0) _expiry[(attachedEntityId, type)] = Time.time + entry.Duration;
                if(_activeEntityVfx.TryGetValue(attachedEntityId, out var active) &&
                   active.TryGetValue(type, out var existing) && existing != null) return;
            }

            var vfxInstance                                                             = GetFromPool(entry);
            if(type == VfxType.Sentry) vfxInstance.GetComponent<EngineerSentry>().Owner = sentryOwner;
            if(targetTransform != null)
            {
                vfxInstance.transform.SetParent(targetTransform);
                // Minion roots are at ground level, hero roots at capsule centre.
                bool minionWard = (type is VfxType.DivineGuard or VfxType.Intervene) &&
                                  targetTransform.TryGetComponent<AI.MinionSync>(out _);
                if(type == VfxType.BriarSnare)
                {
                    var feet = targetTransform.position;
                    if(targetTransform.TryGetComponent<CharacterController>(out var controller) && controller.enabled)
                        feet.y = controller.bounds.min.y;
                    else if(targetTransform.TryGetComponent<Character.CharacterCore>(out _))
                        feet.y -= 1f;
                    vfxInstance.transform.position = feet;
                }
                else vfxInstance.transform.localPosition = Vector3.up * (minionWard ? 2f : 1f);
                vfxInstance.transform.localRotation = Quaternion.identity;
            }
            else
            {
                vfxInstance.transform.SetParent(_rootContainer);
                vfxInstance.transform.position = position;
                vfxInstance.transform.rotation = rotation;
                // Always restore the prefab scale when reusing a previously enlarged effect.
                vfxInstance.transform.localScale = Vector3.Scale(entry.Prefab.transform.localScale,
                    scale == Vector3.zero ? Vector3.one : scale);
            }
            vfxInstance.SetActive(true);

            if(tracked)
            {
                if(!_activeEntityVfx.ContainsKey(attachedEntityId))
                    _activeEntityVfx[attachedEntityId] = new Dictionary<VfxType, GameObject>();

                _activeEntityVfx[attachedEntityId][type] = vfxInstance;
            }
            else
                _timed.Add((vfxInstance, entry.Type, Time.time + entry.Duration));
        }

        internal void PlaySentryShot(int owner, Vector3 origin, Vector3 end, int bounce)
        {
            foreach(var item in _timed)
            {
                if(item.type != VfxType.Sentry || !item.instance) continue;
                var view = item.instance.GetComponent<EngineerSentry>();
                if(view.Owner != owner) continue;
                origin = view.Fire(end, bounce != 0);
                break;
            }
            PlayTeslaArc(origin, end, bounce);
        }

        public void PlayTeslaArc(Vector3 start, Vector3 end, int bounce)
        {
            var entry = vfxDatabase.GetEntry(VfxType.Chain_Tesla);
            if(entry.Prefab == null || (end - start).sqrMagnitude < 0.001f) return;
            var instance = GetFromPool(entry);
            instance.transform.SetPositionAndRotation(start, Quaternion.identity);
            instance.GetComponent<TeslaArc>().Configure(end - start, bounce, entry.Duration);
            instance.SetActive(true);
            _timed.Add((instance, entry.Type, Time.time + entry.Duration));
        }

        public void StopVfx(VfxType type, int attachedEntityId)
        {
            if(type == VfxType.None || attachedEntityId == 0) return;
            _expiry.Remove((attachedEntityId, type));

            if(_activeEntityVfx.TryGetValue(attachedEntityId, out var entityEffects))
            {
                if(entityEffects.Remove(type, out var vfxInstance))
                {
                    Recycle(type, vfxInstance);
                    if(entityEffects.Count == 0)
                        _activeEntityVfx.Remove(attachedEntityId);
                }
            }
        }

        private GameObject GetFromPool(VfxEntry entry)
        {
            if(!_poolDictionary.ContainsKey(entry.Type))
                _poolDictionary[entry.Type] = new Queue<GameObject>();

            while(_poolDictionary[entry.Type].Count > 0)
            {
                var instance = _poolDictionary[entry.Type].Dequeue();
                if(instance != null) return instance;
            }

            var created = Instantiate(entry.Prefab, _rootContainer);
            if(entry.Type == VfxType.Intervene)
                created.GetComponentInChildren<SolarWard>(true).Shield = true;
            // The source Snow Hit prefab loops every second. Keep this pooled impact one-shot.
            if(entry.Type == VfxType.Hit_Cryo)
            {
                foreach(var particles in created.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = particles.main;
                    main.loop = false;
                }
            }
            return created;
        }

        private void Recycle(VfxType type, GameObject obj)
        {
            if(obj == null) return;
            obj.SetActive(false);
            if(obj.transform.parent != _rootContainer) obj.transform.SetParent(_rootContainer);
            _poolDictionary[type].Enqueue(obj);
        }
    }
}
