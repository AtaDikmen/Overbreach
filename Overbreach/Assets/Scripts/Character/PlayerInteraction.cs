using Interfaces;
using UnityEngine;

namespace Character
{
    public class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private float     interactRange = 3f;
        [SerializeField] private LayerMask interactLayer;
        internal                 float     Range => interactRange;

        private readonly Collider[]    _nearby = new Collider[32];
        private          int           _obstacles;
        private          CharacterCore _core;
        private          Camera        _camera;
        private          IInteractable _target;

        public string  PromptKey      => _target?.PromptKey;
        public Vector3 PromptPosition { get; private set; }

        private void Awake()
        {
            _core = GetComponent<CharacterCore>();
            // Occupied sockets keep their Interactable collider under the tower.
            _obstacles = LayerMask.GetMask("Default", "Ground", "Tower");
        }

        private void Start() => BindLocal();

        internal void BindLocal()
        {
            if(_core.InputService == null || !_core.IsLocalHuman) return;
            _core.InputService.OnInteract -= HandleInteraction;
            _core.InputService.OnInteract += HandleInteraction;
        }

        private void OnDestroy()
        {
            if(_core.InputService != null)
                _core.InputService.OnInteract -= HandleInteraction;
        }

        private void Update() => DetectInteractable();

        internal bool InReach(Behaviour target, bool summon = false)
        {
            if(!isActiveAndEnabled || !_core || !_core.CharacterController) return false;
            Vector3 origin = _core.CharacterController.bounds.center;
            int     count  = Physics.OverlapSphereNonAlloc(origin, interactRange, _nearby, interactLayer, QueryTriggerInteraction.Collide);
            for(int i = 0; i < count; i++)
            {
                var hit       = _nearby[i];
                var candidate = hit.GetComponentInParent<IInteractable>();
                if(candidate is not Behaviour { isActiveAndEnabled: true } obj) continue;
                if(summon ? obj is not WarLord.WarLord lord || !lord.Serves(_core.PlayerTeam) : obj != target) continue;
                var point = hit.bounds.center;
                point.y = Mathf.Clamp(origin.y, hit.bounds.min.y, hit.bounds.max.y);
                if(!Physics.Linecast(origin, point, out var obstacle, _obstacles, QueryTriggerInteraction.Ignore) ||
                   obstacle.collider.transform.IsChildOf(obj.transform) || obstacle.collider.transform.IsChildOf(transform)) return true;
            }
            return false;
        }

        private void DetectInteractable()
        {
            var previous = _target;
            _target = null;
            if(!_core.IsInitialized || !_core.IsLocalHuman ||
               !_core.StateMachine.InputEnabled || _core.HealthController.IsDead ||
               Cursor.lockState != CursorLockMode.Locked || Time.timeScale == 0f) return;

            if(_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if(_camera == null) return;

            // Reach starts at the player, independent of the third-person camera offset.
            Vector3 origin    = _core.CharacterController.bounds.center;
            int     count     = Physics.OverlapSphereNonAlloc(origin, interactRange, _nearby, interactLayer, QueryTriggerInteraction.Collide);
            float   bestScore = float.MaxValue;
            for(int i = 0; i < count; i++)
            {
                var collider  = _nearby[i];
                var candidate = collider.GetComponentInParent<IInteractable>();
                if(candidate is not Behaviour { isActiveAndEnabled: true } || !candidate.CanInteract(_core.PlayerTeam)) continue;

                var bounds = collider.bounds;
                var point  = bounds.center;
                point.y = Mathf.Clamp(origin.y, bounds.min.y, bounds.max.y);
                var viewport = _camera.WorldToViewportPoint(point);
                if(viewport.z <= 0 || viewport.x < 0 || viewport.x > 1 || viewport.y < -0.15f || viewport.y > 1.15f) continue;

                // Prefer the crosshair, but tolerate looking over low sockets. Keep a small
                // bias for the visible prompt so adjacent candidates don't flicker.
                float distance = Vector3.Distance(origin, collider.ClosestPoint(origin));
                float score = Mathf.Abs(viewport.x - 0.5f) * 2f + Mathf.Abs(viewport.y - 0.5f) * 0.4f
                                                                + distance / interactRange * 0.5f;
                if(candidate == previous) score -= 0.08f;
                if(score >= bestScore) continue;

                if(Physics.Linecast(origin, point, out var hit, _obstacles, QueryTriggerInteraction.Ignore)
                   && !hit.collider.transform.IsChildOf(candidate.GetTransform()) && !hit.collider.transform.IsChildOf(transform)) continue;

                bestScore      = score;
                _target        = candidate;
                PromptPosition = new Vector3(point.x, bounds.max.y + 0.25f, point.z);
            }
        }

        private void HandleInteraction(bool isPressed)
        {
            if(!isPressed || !isActiveAndEnabled) return;
            DetectInteractable();
            _target?.Interact(_core);
            _target = null;
        }
    }
}
