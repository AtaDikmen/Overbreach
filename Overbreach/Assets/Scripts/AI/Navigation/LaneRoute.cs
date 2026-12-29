using Enums;
using Interfaces;
using UnityEngine;

namespace AI.Navigation
{
    public static class LaneRoute
    {
        // Both first-wave fighters start together at nodes 1 and count - 2, at equal speed.
        internal static bool TryMeetingPoint(IWaypointService route, LaneType    lane,    Team      team,
            out Vector3                                       point, out Vector3 forward, out float travel)
        {
            point  = forward = Vector3.zero;
            travel = 0f;
            int last = (route?.GetWaypointCount(lane) ?? 0) - 2;
            for(int i = 2; i <= last; i++)
            {
                var a = route.GetWaypoint(lane, i - 1);
                var b = route.GetWaypoint(lane, i);
                if(!a.HasValue || !b.HasValue) return false;
                travel += Vector3.Distance(a.Value, b.Value) * 0.5f;
            }
            float remaining = travel;
            for(int i = 2; i <= last; i++)
            {
                var   a      = route.GetWaypoint(lane, i - 1).Value;
                var   delta  = route.GetWaypoint(lane, i).Value - a;
                float length = delta.magnitude;
                if(length < 0.001f) continue;
                if(remaining <= length)
                {
                    point   = a + delta * (remaining / length);
                    forward = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
                    if(team == Team.Red) forward = -forward;
                    return forward.sqrMagnitude > 0.5f;
                }
                remaining -= length;
            }
            return false;
        }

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
