using System;
using System.Collections.Generic;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using VContainer;

namespace VFX
{
    public class VfxPoolManager : MonoBehaviour
    {
        [SerializeField] private VfxDatabase vfxDatabase;
        [SerializeField] private int         initialPoolSize = 5;

        private Dictionary<VfxType, Queue<GameObject>> _poolDictionary;
        private Transform                              _rootContainer;

        [Inject]
        public void Construct()
        {
            _poolDictionary = new Dictionary<VfxType, Queue<GameObject>>();

            var rootGo = new GameObject("--- VFX POOL ---");
            _rootContainer = rootGo.transform;
            DontDestroyOnLoad(rootGo);

            vfxDatabase.Initialize();
        }

        public void PlayVfx(VfxType type, Vector3 position, Quaternion rotation)
        {
            if(type == VfxType.None) return;

            var entry = vfxDatabase.GetEntry(type);
            if(entry.Prefab == null) return;

            GameObject vfxInstance = GetFromPool(entry);

            vfxInstance.transform.position = position;
            vfxInstance.transform.rotation = rotation;
            vfxInstance.SetActive(true);

            // Asenkron olarak belirtilen süre sonunda havuza geri al
            ReturnToPoolDelayed(vfxInstance, entry.Type, entry.Duration).Forget();
        }

        private GameObject GetFromPool(VfxEntry entry)
        {
            if(!_poolDictionary.ContainsKey(entry.Type))
                _poolDictionary[entry.Type] = new Queue<GameObject>();

            if(_poolDictionary[entry.Type].Count > 0)
                return _poolDictionary[entry.Type].Dequeue();

            var newObj = Instantiate(entry.Prefab, _rootContainer);
            return newObj;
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
