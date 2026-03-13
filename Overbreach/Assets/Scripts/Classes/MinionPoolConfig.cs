using Enums;
using UnityEngine;

namespace Classes
{
    [System.Serializable]
    public class MinionPoolConfig
    {
        public MinionType Type;
        public GameObject Prefab;
        public int        InitialPoolSize = 15;
    }
}
