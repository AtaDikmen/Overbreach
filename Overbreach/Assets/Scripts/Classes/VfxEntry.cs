using System;
using Enums;
using UnityEngine;

namespace Classes
{
    [Serializable]
    public struct VfxEntry
    {
        public VfxType    Type;
        public GameObject Prefab;
        public float      Duration; // Ne kadar süre sonra pool'a dönecek?
    }
}
