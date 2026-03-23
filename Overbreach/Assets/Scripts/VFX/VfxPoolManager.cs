using System;
using System.Collections.Generic;
using Classes;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using VContainer;

namespace VFX
{
    public class VfxPoolManager : MonoBehaviour
    {
        [SerializeField] private VfxDatabase vfxDatabase;

        private Dictionary<VfxType, Queue<GameObject>> _poolDictionary      = new Dictionary<VfxType, Queue<GameObject>>();
        private Dictionary<string, GameObject>         _activePersistentVfx = new Dictionary<string, GameObject>();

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

        public void PlayVfx(VfxType type, Vector3 position, Quaternion rotation, int attachedEntityId = 0)
        {
            if(type == VfxType.None) return;

            var entry = vfxDatabase.GetEntry(type);
            if(entry.Prefab == null)
            {
                Debug.LogError($"<color=red>[VfxPoolManager]</color> <b>{type}</b> için veritabanında kayıt yok veya Prefab atanmamış!");
                return;
            }

            // Eğer bu kalıcı bir efektse ve zaten bu adamda oynuyorsa, tekrar oynatma!
            string persistentKey = GetPersistentKey(type, attachedEntityId);
            if(entry.Duration <= 0 && attachedEntityId != 0 && _activePersistentVfx.ContainsKey(persistentKey))
            {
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

            if(entry.Duration <= 0)
            {
                if(attachedEntityId != 0)
                    _activePersistentVfx[persistentKey] = vfxInstance;
            }
            else
                ReturnToPoolDelayed(vfxInstance, entry.Type, entry.Duration).Forget();
        }

        public void StopVfx(VfxType type, int attachedEntityId)
        {
            if(type == VfxType.None || attachedEntityId == 0) return;

            string persistentKey = GetPersistentKey(type, attachedEntityId);

            if(_activePersistentVfx.Remove(persistentKey, out var vfxInstance))
            {
                if(vfxInstance != null)
                {
                    vfxInstance.SetActive(false);
                    vfxInstance.transform.SetParent(_rootContainer);

                    if(_poolDictionary.ContainsKey(type))
                        _poolDictionary[type].Enqueue(vfxInstance);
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

        // Dictionary key'i üretmek için helper method (Örn: "VfxType.Poison_EntityID12345")
        private string GetPersistentKey(VfxType type, int entityId) => $"{type}_{entityId}";
    }
}
