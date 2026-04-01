using System;
using System.Collections.Generic;
using Classes;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;

namespace VFX
{
    public class VfxPoolManager : MonoBehaviour
    {
        [SerializeField] private VfxDatabase vfxDatabase;

        private Dictionary<VfxType, Queue<GameObject>>           _poolDictionary  = new Dictionary<VfxType, Queue<GameObject>>();
        private Dictionary<int, Dictionary<VfxType, GameObject>> _activeEntityVfx = new Dictionary<int, Dictionary<VfxType, GameObject>>();

        private Transform _rootContainer;

        private void Awake()
        {
            var rootGo = new GameObject("--- VFX POOL ---");
            _rootContainer = rootGo.transform;
            DontDestroyOnLoad(rootGo);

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
                    var vfxInstance = kvp.Value;
                    if(vfxInstance != null)
                    {
                        vfxInstance.SetActive(false);
                        vfxInstance.transform.SetParent(_rootContainer);

                        if(_poolDictionary.ContainsKey(kvp.Key))
                            _poolDictionary[kvp.Key].Enqueue(vfxInstance);
                    }
                }
                // Listeden tamamen temizle
                _activeEntityVfx.Remove(entityId);
            }
        }

        public void PlayVfx(VfxType type, Vector3 position, Quaternion rotation, int attachedEntityId = 0)
        {
            if(type == VfxType.None) return;

            var entry = vfxDatabase.GetEntry(type);
            if(entry.Prefab == null) return;

            if(entry.Duration <= 0 && attachedEntityId != 0)
            {
                if(_activeEntityVfx.TryGetValue(attachedEntityId, out var effects) && effects.ContainsKey(type))
                    return;
            }

            var vfxInstance     = GetFromPool(entry);
            var targetTransform = EntityRegistry.GetTransform(attachedEntityId);

            if(targetTransform != null)
            {
                vfxInstance.transform.SetParent(targetTransform);
                vfxInstance.transform.localPosition = Vector3.up * 1.0f;
                vfxInstance.transform.localRotation = Quaternion.identity;
            }
            else
            {
                vfxInstance.transform.SetParent(_rootContainer);
                vfxInstance.transform.position = position;
                vfxInstance.transform.rotation = rotation;
            }
            vfxInstance.SetActive(true);

            if(entry.Duration <= 0 && attachedEntityId != 0)
            {
                if(!EntityRegistry.IsAlive(attachedEntityId))
                    return;

                if(!_activeEntityVfx.ContainsKey(attachedEntityId))
                    _activeEntityVfx[attachedEntityId] = new Dictionary<VfxType, GameObject>();

                _activeEntityVfx[attachedEntityId][type] = vfxInstance;
            }
            else
                ReturnToPoolDelayed(vfxInstance, entry.Type, entry.Duration).Forget();
        }

        public void StopVfx(VfxType type, int attachedEntityId)
        {
            if(type == VfxType.None || attachedEntityId == 0) return;

            if(_activeEntityVfx.TryGetValue(attachedEntityId, out var entityEffects))
            {
                if(entityEffects.Remove(type, out var vfxInstance))
                {
                    if(vfxInstance != null)
                    {
                        vfxInstance.SetActive(false);
                        vfxInstance.transform.SetParent(_rootContainer);

                        if(_poolDictionary.ContainsKey(type))
                            _poolDictionary[type].Enqueue(vfxInstance);
                    }

                    if(entityEffects.Count == 0)
                        _activeEntityVfx.Remove(attachedEntityId);
                }
            }
        }

        private GameObject GetFromPool(VfxEntry entry)
        {
            if(!_poolDictionary.ContainsKey(entry.Type))
                _poolDictionary[entry.Type] = new Queue<GameObject>();

            if(_poolDictionary[entry.Type].Count > 0)
                return _poolDictionary[entry.Type].Dequeue();

            return Instantiate(entry.Prefab, _rootContainer);
        }

        private async UniTaskVoid ReturnToPoolDelayed(GameObject obj, VfxType type, float duration)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(duration));

            if(obj == null) return;

            obj.SetActive(false);
            obj.transform.SetParent(_rootContainer);

            if(_poolDictionary.ContainsKey(type))
                _poolDictionary[type].Enqueue(obj);
        }
    }
}
