using System.Collections.Generic;
using AI.Navigation;
using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using TowerSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Pages
{
    internal sealed class BattleMap : System.IDisposable
    {
        private readonly static Color Ink   = new Color32(8, 17, 30, 255);
        private readonly static Color Gold  = new Color32(255, 219, 150, 255);
        private readonly static Color Ally  = new Color32(98, 231, 222, 255);
        private readonly static Color Enemy = new Color32(255, 119, 121, 255);
        private readonly static Color Stone = new Color32(122, 138, 150, 255);

        private readonly CharacterCore    _hero;
        private readonly RiftwalkerCombat _rift;
        private readonly VisualElement    _layer, _field;
        private readonly Button           _cancel;
        private readonly List<Vector3[]>  _lanes     = new();
        private readonly List<LaneType>   _laneNames = new();
        private readonly List<Gate>       _gates     = new();
        private readonly VisualElement    _gateList;
        private readonly Label            _hint;

        private sealed class Gate
        {
            public          RiftwalkerCombat Caster;
            public          Vector3          Start, End;
            public          int              Seconds;
            public          string           Lane;
            public          float            AnnounceUntil;
            public          bool             Seen;
            public readonly Label            Notice = new() { pickingMode = PickingMode.Ignore };
        }

        private readonly TowerSocket[] _sockets;
        private readonly List<Button>  _targets = new();
        private          Bounds        _bounds;
        private          bool          _expanded;
        private          float         _nextUpdate;
        private          TowerSocket   _hover;

        internal BattleMap(VisualElement root, CharacterCore hero)
        {
            _hero           =  hero;
            _rift           =  hero.CombatSystem as RiftwalkerCombat;
            _layer          =  root.Q("MapLayer");
            _field          =  _layer.Q("Battlefield");
            _hint           =  _layer.Q<Label>("GateHint");
            _gateList       =  _layer.Q("GateList");
            _cancel         =  _layer.Q<Button>("GateCancel");
            _cancel.clicked += Cancel;

            // Fit once to the level. Moving heroes must never resize the map.
            _sockets = Object.FindObjectsByType<TowerSocket>();
            _bounds  = new Bounds(_sockets.Length > 0 ? _sockets[0].transform.position : hero.transform.position, Vector3.zero);
            var routes = Object.FindAnyObjectByType<WaypointManager>();
            if(routes)
            {
                foreach(LaneType lane in System.Enum.GetValues(typeof(LaneType)))
                {
                    var nodes = new List<Vector3>();
                    for(int i = 0; i < routes.GetWaypointCount(lane); i++)
                    {
                        if(routes.GetWaypoint(lane, i) is not Vector3 point) continue;
                        nodes.Add(point);
                        _bounds.Encapsulate(point);
                    }
                    if(nodes.Count < 2) continue;
                    _lanes.Add(nodes.ToArray());
                    _laneNames.Add(lane);
                }
            }
            foreach(var socket in _sockets) _bounds.Encapsulate(socket.transform.position);

            if(_rift)
            {
                foreach(var socket in _sockets)
                {
                    var target = new Button(() => _rift.ChooseGate(socket)) { text = socket.SocketID.ToString() };
                    target.AddToClassList("gate-target");
                    var point = Project(socket.transform.position);
                    target.style.left = Length.Percent(point.x * 100);
                    target.style.top  = Length.Percent(point.y * 100);
                    target.RegisterCallback<PointerEnterEvent>(_ => _hover = socket);
                    target.RegisterCallback<PointerLeaveEvent>(_ => _hover = null);
                    _field.Add(target);
                    _targets.Add(target);
                }
            }
            _field.generateVisualContent += Draw;
            _layer.style.display         =  DisplayStyle.Flex;
        }

        private void Cancel()
        {
            if(_rift) _rift.CancelMap();
        }

        public void Dispose()
        {
            Cancel();
            _cancel.clicked              -= Cancel;
            _field.generateVisualContent -= Draw;
            _field.Clear();
            _gateList.Clear();
            _gates.Clear();
            _layer.RemoveFromClassList("gate-open");
            _layer.pickingMode   = PickingMode.Ignore;
            _layer.style.display = DisplayStyle.None;
        }

        internal void Tick()
        {
            if(!_hero) return;
            bool open = _rift && _rift.SelectingGate;
            if(open != _expanded)
            {
                _expanded = open;
                _hover    = null;
                _layer.EnableInClassList("gate-open", open);
                _layer.pickingMode = open ? PickingMode.Position : PickingMode.Ignore;
                if(open)
                {
                    _layer.BringToFront();
                    bool tr = SkillReadout.Turkish;
                    _layer.Q<Label>("GateTitle").text = tr ? "İKİZ GEÇİTLER" : "TWIN GATES";
                    _cancel.text                      = tr ? "İptal   [R]" : "Cancel   [R]";
                }
            }
            else if(Time.unscaledTime < _nextUpdate) return;

            _nextUpdate = Time.unscaledTime + 0.05f;
            RefreshGates();
            if(open)
            {
                _hint.text = _hover && _hover.AllowsGate(_hero.PlayerTeam)
                    ? LaneName(_hover.transform.position)
                    : SkillReadout.Turkish
                        ? "Bir dost soketi seç"
                        : "Choose an allied socket";
                for(int i = 0; i < _targets.Count; i++)
                {
                    var socket = _sockets[i];
                    _targets[i].EnableInClassList("available", socket && socket.AllowsGate(_hero.PlayerTeam));
                }
            }
            _field.MarkDirtyRepaint();
        }

        // A socket can sit between widely spaced waypoints. Compare distances to road segments in XZ.
        private string LaneName(Vector3 point)
        {
            float     best    = float.PositiveInfinity;
            LaneType? nearest = null;
            point.y = 0;
            for(int i = 0; i < _lanes.Count; i++)
            {
                var lane = _lanes[i];
                for(int j = 1; j < lane.Length; j++)
                {
                    var a          = lane[j - 1];
                    var edge       = lane[j] - a;
                    a.y = edge.y   = 0;
                    float t        = Mathf.Clamp01(Vector3.Dot(point - a, edge) / Mathf.Max(.0001f, edge.sqrMagnitude));
                    float distance = (point - a - edge * t).sqrMagnitude;
                    if(distance >= best) continue;
                    best    = distance;
                    nearest = _laneNames[i];
                }
            }
            bool tr = SkillReadout.Turkish;
            return nearest switch
                   {
                       LaneType.Top    => tr ? "Üst koridor" : "Top lane",
                       LaneType.Mid    => tr ? "Orta koridor" : "Mid lane",
                       LaneType.Bottom => tr ? "Alt koridor" : "Bottom lane",
                       _               => tr ? "Dost kule" : "Allied tower"
                   };
        }

        private void RefreshGates()
        {
            foreach(var gate in _gates) gate.Seen = false;
            foreach(var player in PlayerRegistry.Players)
            {
                if(!player || !player.IsInitialized || _hero.PlayerTeam == Team.Neutral ||
                   player.PlayerTeam != _hero.PlayerTeam || player.CombatSystem is not RiftwalkerCombat caster ||
                   !caster.TryGetGate(out var start, out var end, out int seconds)) continue;
                ShowGate(caster, start, end, seconds);
            }
            for(int i = _gates.Count - 1; i >= 0; i--)
            {
                if(_gates[i].Seen) continue;
                _gates[i].Notice.RemoveFromHierarchy();
                _gates.RemoveAt(i);
            }
        }

        private void ShowGate(RiftwalkerCombat caster, Vector3 start, Vector3 end, int seconds)
        {
            Gate current = null;
            foreach(var item in _gates)
                if(item.Caster == caster)
                {
                    current = item;
                    break;
                }
            if(current == null)
            {
                current = new Gate { Caster = caster };
                _gates.Add(current);
                _gateList.Add(current.Notice);
            }
            current.Seen = true;
            bool opened = current.End != end || current.Start != start || seconds > current.Seconds;
            if(opened)
            {
                current.Start         = start;
                current.End           = end;
                current.Lane          = LaneName(end);
                current.AnnounceUntil = Time.unscaledTime + 2.5f;
            }
            bool announce = Time.unscaledTime < current.AnnounceUntil;
            if(!opened && current.Seconds == seconds && current.Notice.ClassListContains("opening") == announce) return;
            current.Seconds = seconds;
            current.Notice.EnableInClassList("opening", announce);
            string title = announce ? (SkillReadout.Turkish ? "GEÇİT AÇILDI\n" : "GATE OPEN\n") : "";
            current.Notice.text = $"{title}{current.Lane}   {seconds} {(SkillReadout.Turkish ? "sn" : "s")}";
        }

        // Same inset and north-up XZ projection for the buttons and the canvas.
        private Vector2 Project(Vector3 world) => new(
            Mathf.Lerp(0.08f, 0.92f, Mathf.InverseLerp(_bounds.min.x, _bounds.max.x, world.x)),
            Mathf.Lerp(0.94f, 0.06f, Mathf.InverseLerp(_bounds.min.z, _bounds.max.z, world.z)));

        private void Draw(MeshGenerationContext context)
        {
            if(!_hero) return;
            var p    = context.painter2D;
            var size = _field.contentRect.size;
            Vector2 Map(Vector3 pos) => Vector2.Scale(Project(pos), size);
            float scale = _expanded ? 1.6f : 1;
            Team  team  = _hero.PlayerTeam;
            var   blue  = team == Team.Blue ? Ally : Enemy;
            var   red   = team == Team.Red ? Ally : Enemy;

            // Trace the roads twice to give each a dark outer bank and a light centre.
            for(int pass = 0; pass < 2; pass++)
            {
                p.lineWidth   = (pass == 0 ? 9 : 3) * scale;
                p.strokeColor = pass == 0 ? new Color32(29, 51, 68, 255) : new Color32(82, 108, 123, 255);
                p.lineJoin    = LineJoin.Round;
                foreach(var lane in _lanes)
                {
                    p.BeginPath();
                    p.MoveTo(Map(lane[0]));
                    for(int i = 1; i < lane.Length; i++) p.LineTo(Map(lane[i]));
                    p.Stroke();
                }
            }
            foreach(var lane in _lanes)
            {
                Diamond(p, Map(lane[0]), 7 * scale, blue);
                Diamond(p, Map(lane[^1]), 7 * scale, red);
            }

            var origin = Map(_hero.transform.position);
            if(_expanded && _hover && _hover.AllowsGate(team))
            {
                p.strokeColor = Ally;
                p.lineWidth   = 2;
                p.BeginPath();
                p.MoveTo(origin);
                p.LineTo(Map(_hover.transform.position));
                p.Stroke();
            }
            foreach(var socket in _sockets)
            {
                if(!socket) continue;
                var color = socket.AllowsGate(Team.Blue) ? blue : socket.AllowsGate(Team.Red) ? red : Stone;
                Diamond(p, Map(socket.transform.position), 4.5f * scale, color);
            }
            var players = PlayerRegistry.Players;
            for(int i = 0; i < players.Count; i++)
            {
                var ally = players[i];
                if(!ally || ally == _hero || team == Team.Neutral || ally.PlayerTeam != team ||
                   !ally.IsInitialized || ally.HealthController.IsDead) continue;
                p.BeginPath();
                p.Arc(Map(ally.transform.position), 4 * scale, 0, 360);
                Fill(p, Ally);
            }

            foreach(var gate in _gates)
            {
                var from = Map(gate.Start);
                var to   = Map(gate.End);
                p.strokeColor = new Color32(121, 187, 255, 185);
                p.lineWidth   = 1.5f * scale;
                p.BeginPath();
                p.MoveTo(from);
                p.LineTo(to);
                p.Stroke();
                Portal(p, from, scale, Ally);
                Portal(p, to, scale, Gold);
            }

            var forward = _hero.transform.forward;
            var dir     = new Vector2(forward.x, -forward.z).normalized * scale;
            var side    = Vector2.Perpendicular(dir);
            p.BeginPath();
            p.MoveTo(origin + dir * 10);
            p.LineTo(origin - dir * 7 + side * 7);
            p.LineTo(origin - dir * 4);
            p.LineTo(origin - dir * 7 - side * 7);
            Fill(p, Gold);
        }

        private static void Portal(Painter2D p, Vector2 center, float scale, Color color)
        {
            p.BeginPath();
            p.Arc(center, (8.5f + Mathf.Sin(Time.unscaledTime * 5)) * scale, 0, 360);
            p.lineWidth   = 4 * scale;
            p.strokeColor = Ink;
            p.Stroke();
            p.lineWidth   = 2 * scale;
            p.strokeColor = color;
            p.Stroke();
        }

        private static void Diamond(Painter2D p, Vector2 center, float radius, Color color)
        {
            p.BeginPath();
            p.MoveTo(center + Vector2.up * radius);
            p.LineTo(center + Vector2.right * radius);
            p.LineTo(center + Vector2.down * radius);
            p.LineTo(center + Vector2.left * radius);
            Fill(p, color);
        }

        private static void Fill(Painter2D p, Color color)
        {
            p.ClosePath();
            p.fillColor = color;
            p.Fill();
            p.strokeColor = Ink;
            p.lineWidth   = 1.5f;
            p.Stroke();
        }
    }
}
