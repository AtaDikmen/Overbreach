using System;
using Character.Combat.Projectile;
using Enums;
using Interfaces;
using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    // Sample the final camera and animated hand together, after Cinemachine and spine correction.
    [DefaultExecutionOrder(1000)]
    public sealed class ProjectileAim : MonoBehaviour
    {
        private CharacterCore  _core;
        private Camera         _camera;
        private BaseProjectile _preview,       _queued;
        private Transform      _previewSocket, _queuedSocket;
        private float          _damage;
        private LineRenderer   _path, _marker;
        private Material       _material;

        private void Awake() => _core = GetComponent<CharacterCore>();

        public void Preview(GameObject prefab, Transform socket)
        {
            _preview       = prefab.GetComponent<BaseProjectile>();
            _previewSocket = socket;
        }

        public void Queue(GameObject prefab, Transform socket, float damage)
        {
            _queued       = prefab.GetComponent<BaseProjectile>();
            _queuedSocket = socket;
            _damage       = damage;
        }

        public void ClearPreview()
        {
            _preview = null;
            if(_path != null) _path.enabled = _marker.enabled = false;
        }

        private void OnDisable()
        {
            _queued = null;
            ClearPreview();
        }

        private void OnDestroy()
        {
            if(_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            if(_queued == null && _preview == null) return;
            if(!_core.IsInitialized || !_core.RealtimeView.isOwnedLocallySelf || _core.HealthController.IsDead)
            {
                _queued = null;
                ClearPreview();
                return;
            }
            if(!_core.IsBot)
            {
                if(_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
                if(_camera == null) return;
            }
            else if(_queued == null) return;

            bool firing     = _queued != null;
            var  projectile = firing ? _queued : _preview;
            var  socket     = firing ? _queuedSocket : _previewSocket;
            var  chest      = transform.position + Vector3.up * (_core.CharacterController.height * 0.7f);
            var ray = _core.IsBot ? new Ray(chest, _core.BotAimPoint - chest +
                                                   AI.BotDuel.Lead(_core.BotAimVelocity, Vector3.Distance(chest, _core.BotAimPoint), projectile.FlightSpeed))
                : _camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var shot = projectile is WarriorSlashProjectile
                ? SolveSlash(ray.direction, transform, _core.PlayerTeam, projectile.TravelRange, projectile.WorldRadius)
                : Solve(ray, chest, socket != null ? socket.position : chest, transform,
                    _core.PlayerTeam, projectile.TravelRange, projectile.WorldRadius);
            if(!firing)
            {
                Draw(shot, _camera.transform);
                return;
            }

            _queued = null;
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _core.RealtimeView.realtime
                          };
            var obj = Realtime.Instantiate("Projectile/" + projectile.name, shot.Origin,
                Quaternion.LookRotation(shot.Direction), options);
            if(_core.CombatSystem is ArcherCombat archer && obj.TryGetComponent<RicochetArrowProjectile>(out var arrow))
                arrow.ApplyPerks(archer);
            obj.GetComponent<BaseProjectile>().Initialize(_core.CombatBroadcaster, _core.VfxManager,
                shot.Direction, _damage, true);
        }

        public struct Shot
        {
            public Vector3 Origin, Direction, End, Marker;
            public bool    Blocked;
        }

        // Queries run sequentially on the Unity main thread. Grow on saturation so a crowded
        // lane cannot discard the nearest hit. Physics does not guarantee result order.
        private static RaycastHit[] _hits = new RaycastHit[32];

        private static bool Trace(Ray ray,       float          distance, float radius, Transform owner, Team team,
            bool                      worldOnly, out RaycastHit nearest)
        {
            nearest = default;
            int count;
            while(true)
            {
                count = radius > 0f
                    ? Physics.SphereCastNonAlloc(ray, radius, _hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    : Physics.RaycastNonAlloc(ray, _hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if(count < _hits.Length) break;
                Array.Resize(ref _hits, _hits.Length * 2);
            }
            bool found = false;
            for(int i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if(hit.distance > distance) continue;
                var c = hit.collider;
                if(c.transform.IsChildOf(owner) || c.GetComponentInParent<BaseProjectile>() != null) continue;
                var health = c.GetComponentInParent<HealthController>();
                if(health != null && (worldOnly || health.IsDead || health.EntityID == 0)) continue;
                if(team != Team.Neutral && c.GetComponentInParent<ITeamable>()?.Team == team) continue;
                found    = true;
                nearest  = hit;
                distance = hit.distance;
            }
            return found;
        }

        public static bool WorldHit(Ray ray, float distance, float radius, Transform owner, Team team,
            out RaycastHit              hit) => Trace(ray, distance, radius, owner, team, true, out hit);

        // A blade wave travels level from the player's centre, independent of the swinging hand.
        internal static Shot SolveSlash(Vector3 aim, Transform owner, Team team, float range, float radius)
        {
            var heading                                = Vector3.ProjectOnPlane(aim, Vector3.up);
            if(heading.sqrMagnitude < 0.0001f) heading = Vector3.ProjectOnPlane(owner.forward, Vector3.up);
            var origin                                 = owner.position;
            return Solve(new Ray(origin, heading.normalized), origin, origin, owner, team, range, radius);
        }

        public static Shot Solve(Ray view,  Vector3 chest, Vector3 socket, Transform owner, Team team,
            float                    range, float   radius)
        {
            // Exclude scenery between the third-person camera and the player's depth plane.
            float   depth  = Mathf.Max(0f, Vector3.Dot(chest - view.origin, view.direction));
            var     sight  = new Ray(view.GetPoint(depth), view.direction);
            bool    aimed  = Trace(sight, range, 0f, owner, team, false, out var aim);
            Vector3 target = aimed ? aim.point : sight.GetPoint(range);

            // Never spawn on the far side of cover or fire backwards at a close target.
            Vector3 reach = socket - chest;
            if(Vector3.Dot(target - socket, view.direction) <= 0.01f ||
               (reach.sqrMagnitude > 0.0001f && WorldHit(new Ray(chest, reach), reach.magnitude,
                   radius, owner, team, out _)))
                socket = chest;

            Vector3 delta     = target - socket;
            Vector3 direction = delta.sqrMagnitude > 0.0001f ? delta.normalized : view.direction;
            var     path      = new Ray(socket, direction);
            var     shot      = new Shot { Origin = socket, Direction = direction, End = path.GetPoint(range) };
            if(WorldHit(path, range, radius, owner, team, out var wall))
            {
                shot.End     = path.GetPoint(wall.distance);
                shot.Blocked = !aimed || (wall.collider != aim.collider && wall.distance < delta.magnitude);
            }
            // A piercing shot can continue past the crosshair target. Keep the ring on the
            // intended contact and extend only the line to the end of the flight.
            shot.Marker = aimed && delta.magnitude < Vector3.Distance(socket, shot.End) ? target : shot.End;
            return shot;
        }

        private LineRenderer MakeLine(string label, int points, bool loop)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial    = _material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows    = false;
            line.useWorldSpace     = true;
            line.positionCount     = points;
            line.loop              = loop;
            return line;
        }

        private void Draw(Shot shot, Transform cameraTransform)
        {
            if(_path == null)
            {
                _material = new Material(Resources.Load<Shader>("CombatFeedback"));
                _material.SetFloat("_Shape", 3f);
                _path   = MakeLine("Flight path", 2, false);
                _marker = MakeLine("Flight limit", 32, true);
            }
            _path.enabled = _marker.enabled   = true;
            var color                         = shot.Blocked ? new Color(1f, 0.24f, 0.08f) : new Color(0.22f, 0.94f, 1f);
            _path.startColor = _path.endColor = _marker.startColor = _marker.endColor = color;
            float size                        = Mathf.Max(0.08f, Vector3.Distance(cameraTransform.position, shot.Marker) * 0.009f);
            _path.startWidth = 0.055f;
            _path.endWidth   = size * 0.35f;
            _path.SetPosition(0, shot.Origin);
            _path.SetPosition(1, shot.End);
            _marker.widthMultiplier = size * 0.28f;
            for(int i = 0; i < _marker.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / _marker.positionCount;
                _marker.SetPosition(i, shot.Marker + size * (cameraTransform.right * Mathf.Cos(angle) +
                                                             cameraTransform.up * Mathf.Sin(angle)));
            }
        }
    }
}
