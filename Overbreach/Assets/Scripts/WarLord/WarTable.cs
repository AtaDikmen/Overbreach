using System.Collections.Generic;
using AI;
using AI.Navigation;
using Enums;
using TowerSystem;
using UnityEngine;

namespace WarLord
{
    public sealed class WarTable : MonoBehaviour
    {
        [SerializeField] private Renderer  banner, blueNexus, redNexus;
        [SerializeField] private Transform road,   tower,     stone;

        private          TowerSocket[]   _sockets;
        private          MinionSync[]    _minions;
        private readonly List<Transform> _towers = new();
        private readonly List<Transform> _stones = new();
        private readonly List<Wave>      _waves  = new();
        private          Bounds          _bounds;
        private          Mesh            _roads;
        private          float           _direction, _nextRefresh, _nextScan;

        private struct Wave
        {
            public Team     Team;
            public LaneType Lane;
            public float    Start;
            public Vector3  Sum;
            public int      Count;
        }

        private Material ColorFor(Team team) => (team == Team.Blue ? blueNexus : redNexus).sharedMaterial;

        internal void Initialize(Team team)
        {
            banner.sharedMaterial = ColorFor(team);
            _direction            = team == Team.Blue ? -1 : 1;
            var routes = FindAnyObjectByType<WaypointManager>();
            if(!routes || routes.GetWaypoint(LaneType.Mid, 0) is not Vector3 blue ||
               routes.GetWaypoint(LaneType.Mid, routes.GetWaypointCount(LaneType.Mid) - 1) is not Vector3 red) return;

            _bounds = new Bounds(blue, Vector3.zero);
            var segments = new List<(Vector3 a, Vector3 b)>();
            foreach(LaneType lane in System.Enum.GetValues(typeof(LaneType)))
            {
                Vector3? previous = null;
                for(int i = 0; i < routes.GetWaypointCount(lane); i++)
                {
                    if(routes.GetWaypoint(lane, i) is not Vector3 point) continue;
                    _bounds.Encapsulate(point);
                    if(previous.HasValue) segments.Add((previous.Value, point));
                    previous = point;
                }
            }

            _sockets = FindObjectsByType<TowerSocket>();
            foreach(var socket in _sockets) _bounds.Encapsulate(socket.transform.position);
            var pieces = new List<CombineInstance>(segments.Count);
            var filter = road.GetComponent<MeshFilter>();
            foreach(var (a, b) in segments)
            {
                var delta = Project(b) - Project(a);
                if(delta.sqrMagnitude < .000001f) continue;
                pieces.Add(new CombineInstance
                           {
                               mesh = filter.sharedMesh,
                               transform = Matrix4x4.TRS(Project((a + b) / 2), Quaternion.LookRotation(delta),
                                   new Vector3(.021f, .004f, delta.magnitude + .012f))
                           });
            }
            _roads = new Mesh { name = "Lane routes" };
            _roads.CombineMeshes(pieces.ToArray());
            filter.sharedMesh = _roads;
            road.gameObject.SetActive(true);
            blueNexus.transform.localPosition = Project(blue) + Vector3.up * .085f;
            redNexus.transform.localPosition  = Project(red) + Vector3.up * .085f;
            blueNexus.gameObject.SetActive(true);
            redNexus.gameObject.SetActive(true);
        }

        private void OnDestroy()
        {
            if(_roads) Destroy(_roads);
        }

        private Vector3 Project(Vector3 world)
        {
            var p = world - _bounds.center;
            return new Vector3(_direction * p.x * 1.65f / Mathf.Max(1, _bounds.size.x),
                1.02f, _direction * p.z * 1.01f / Mathf.Max(1, _bounds.size.z));
        }

        internal void Refresh()
        {
            if(_sockets == null || Time.time < _nextRefresh) return;
            _nextRefresh = Time.time + .25f;
            int count = 0;
            foreach(var socket in _sockets)
            {
                if(!socket || socket.Occupant == Team.Neutral) continue;
                Place(_towers, tower, count++, socket.Occupant, socket.transform.position);
            }
            HideUnused(_towers, count);

            // Pooled minions change activity more often than new objects are created.
            if(_minions == null || Time.time >= _nextScan)
            {
                _minions  = FindObjectsByType<MinionSync>();
                _nextScan = Time.time + 2;
            }
            _waves.Clear();
            foreach(var unit in _minions)
            {
                if(!unit || !unit.IsActive || unit.Team == Team.Neutral || unit.CurrentStateEnum == MinionStateEnum.Dead) continue;
                AddUnit(unit);
            }
            for(int i = 0; i < _waves.Count; i++)
            {
                var wave = _waves[i];
                Place(_stones, stone, i, wave.Team, wave.Sum / wave.Count);
            }
            HideUnused(_stones, _waves.Count);
        }

        // Group staggered spawns inside half of the 30-second wave interval.
        private void AddUnit(MinionSync unit)
        {
            for(int i = 0; i < _waves.Count; i++)
            {
                var wave = _waves[i];
                if(wave.Team != unit.Team || wave.Lane != unit.CurrentLane ||
                   Mathf.Abs(unit.ActivatedAt - wave.Start) > 14) continue;
                wave.Sum += unit.transform.position;
                wave.Count++;
                _waves[i] = wave;
                return;
            }
            _waves.Add(new Wave
                       {
                           Team = unit.Team, Lane                = unit.CurrentLane, Start = unit.ActivatedAt,
                           Sum  = unit.transform.position, Count = 1
                       });
        }

        private void Place(List<Transform> pool, Transform template, int index, Team team, Vector3 position)
        {
            if(index == pool.Count) pool.Add(Instantiate(template, transform));
            var token = pool[index];
            token.localPosition                           = Project(position) + Vector3.up * (template.localScale.y / 2);
            token.GetComponent<Renderer>().sharedMaterial = ColorFor(team);
            token.gameObject.SetActive(true);
        }

        private static void HideUnused(List<Transform> pool, int used)
        {
            for(int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }
    }
}
