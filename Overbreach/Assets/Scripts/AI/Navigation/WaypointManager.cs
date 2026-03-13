using System.Collections.Generic;
using Classes;
using Enums;
using Interfaces;
using UnityEngine;

namespace AI.Navigation
{
    public class WaypointManager : MonoBehaviour, IWaypointService
    {
        [Header("Map Lanes Configuration")]
        [SerializeField] private List<Lane> mapLanes = new List<Lane>();

        private Dictionary<LaneType, List<Vector3>> _cachedLaneData;

        private void Awake()
        {
            InitializeWaypoints();
        }

        private void InitializeWaypoints()
        {
            _cachedLaneData = new Dictionary<LaneType, List<Vector3>>();

            foreach(var lane in mapLanes)
            {
                var positions = new List<Vector3>();
                foreach(var node in lane.Nodes)
                {
                    if(node != null)
                        positions.Add(node.position);
                }

                _cachedLaneData[lane.LaneType] = positions;
            }
        }

        /// <summary>
        /// İstenilen koridordaki spesifik bir düğüm noktasının pozisyonunu döndürür.
        /// </summary>
        public Vector3? GetWaypoint(LaneType laneType, int index)
        {
            if(_cachedLaneData.TryGetValue(laneType, out var nodes))
            {
                if(index >= 0 && index < nodes.Count)
                    return nodes[index];
            }
            return null;
        }

        /// <summary>
        /// Minyonun koridorun sonuna (Ana Üsse) ulaşıp ulaşmadığını kontrol eder.
        /// </summary>
        public bool IsLastWaypoint(LaneType laneType, int index)
        {
            if(_cachedLaneData.TryGetValue(laneType, out var nodes))
            {
                return index >= nodes.Count - 1;
            }
            return true;
        }

        public int GetWaypointCount(LaneType laneType)
        {
            if(_cachedLaneData != null && _cachedLaneData.TryGetValue(laneType, out var nodes))
                return nodes.Count;

            var lane = mapLanes.Find(x => x.LaneType == laneType);
            return lane != null ? lane.Nodes.Count : 0;
        }

        #region LEVEL DESIGN GIZMOS
        private void OnDrawGizmos()
        {
            if(mapLanes == null) return;

            foreach(var lane in mapLanes)
            {
                for(int i = 0; i < lane.Nodes.Count; i++)
                {
                    if(lane.Nodes[i] == null) continue;

                    if(i == 0) Gizmos.color                         = Color.blue;
                    else if(i == lane.Nodes.Count - 1) Gizmos.color = Color.red;
                    else Gizmos.color                               = Color.green;

                    Gizmos.DrawSphere(lane.Nodes[i].position, 0.5f);

                    if(i < lane.Nodes.Count - 1 && lane.Nodes[i + 1] != null)
                    {
                        Gizmos.color = Color.yellow;
                        Gizmos.DrawLine(lane.Nodes[i].position, lane.Nodes[i + 1].position);
                    }
                }
            }
        }
        #endregion
    }
}
