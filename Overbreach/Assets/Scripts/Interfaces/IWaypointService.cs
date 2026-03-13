using Enums;
using UnityEngine;

namespace Interfaces
{
    public interface IWaypointService
    {
        Vector3? GetWaypoint(LaneType      laneType, int index);
        bool     IsLastWaypoint(LaneType   laneType, int index);
        int      GetWaypointCount(LaneType laneType);
    }
}
