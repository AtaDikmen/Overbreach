using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.Managers
{
    /// <summary>
    /// Ağdaki ID'ler ile Sahnedeki Transformları eşleştiren ve global entity olaylarını yöneten kayıt sistemi.
    /// </summary>
    public static class EntityRegistry
    {
        private readonly static Dictionary<int, Transform> _entities     = new Dictionary<int, Transform>();
        private readonly static HashSet<int>               _deadEntities = new HashSet<int>();

        public static event Action<int> OnEntityDied;

        public static void Register(int entityID, Transform targetTransform)
        {
            if(entityID == 0 || targetTransform == null) return;
            _entities[entityID] = targetTransform;
            _deadEntities.Remove(entityID);
        }

        public static void Unregister(int entityID)
        {
            if(entityID == 0) return;
            _entities.Remove(entityID);
            _deadEntities.Remove(entityID);
        }

        public static void NotifyDeath(int entityID)
        {
            if(entityID == 0) return;
            _deadEntities.Add(entityID);
            OnEntityDied?.Invoke(entityID);
        }
        
        public static void NotifyRevive(int entityID)
        {
            if (entityID == 0) return;
            _deadEntities.Remove(entityID);
        }
        
        public static bool IsAlive(int entityID)
        {
            return _entities.ContainsKey(entityID) && !_deadEntities.Contains(entityID);
        }

        public static Transform GetTransform(int entityID) => _entities.GetValueOrDefault(entityID);
    }
}
