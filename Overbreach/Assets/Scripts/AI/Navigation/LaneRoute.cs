using Enums;
using Interfaces;
using UnityEngine;

namespace AI.Navigation
{
    public static class LaneRoute
    {
        public static bool TryProject(IWaypointService route,   LaneType lane, Team team, Vector3 position,
            out Vector3                                closest, out int  next)
        {
            closest = position;
            next    = -1;
            float best  = float.PositiveInfinity;
            int   count = route?.GetWaypointCount(lane) ?? 0;
            for(int i = 1; i < count; i++)
            {
                var a = route.GetWaypoint(lane, i - 1);
                var b = route.GetWaypoint(lane, i);
                if(!a.HasValue || !b.HasValue) continue;
                var segment = b.Value - a.Value;
                if(segment.sqrMagnitude < 0.001f) continue;
                float t        = Mathf.Clamp01(Vector3.Dot(position - a.Value, segment) / segment.sqrMagnitude);
                var   point    = a.Value + segment * t;
                float distance = (position - point).sqrMagnitude;
                if(distance >= best) continue;
                best    = distance;
                closest = point;
                next    = team == Team.Red ? i - 1 : i;
            }
            return next >= 0;
        }
    }
}
