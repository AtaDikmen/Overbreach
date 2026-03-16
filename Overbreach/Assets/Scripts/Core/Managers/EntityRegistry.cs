using System.Collections.Generic;
using UnityEngine;

namespace Core.Managers
{
    /// <summary>
    /// Ağdaki ID'ler ile Sahnedeki Transformları eşleştiren performanslı kayıt sistemi.
    /// </summary>
    public static class EntityRegistry
    {
        private readonly static Dictionary<int, Transform> _entities = new Dictionary<int, Transform>();

        public static void Register(int entityID, Transform targetTransform)
        {
            if (entityID == 0 || targetTransform == null) return;
            _entities[entityID] = targetTransform;
        }

        public static void Unregister(int entityID)
        {
            if (entityID == 0) return;
            _entities.Remove(entityID);
        }

        public static Transform GetTransform(int entityID) => _entities.GetValueOrDefault(entityID);
    }
}
