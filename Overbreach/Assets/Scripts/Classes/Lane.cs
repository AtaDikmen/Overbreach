using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace Classes
{
    [System.Serializable]
    public class Lane
    {
        public LaneType LaneType;
        [Tooltip("Sahnede dizilmiş boş GameObject'leri sırasıyla buraya sürükleyin.")]
        public List<Transform> Nodes = new List<Transform>();
    }
}
