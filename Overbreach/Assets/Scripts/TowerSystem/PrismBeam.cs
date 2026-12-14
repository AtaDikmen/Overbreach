using Character;
using Core.Managers;
using UnityEngine;

namespace TowerSystem
{
    [RequireComponent(typeof(TowerSync))]
    public sealed class PrismBeam : MonoBehaviour
    {
        [SerializeField] private LineRenderer core;
        [SerializeField] private LineRenderer halo;
        [SerializeField] private Transform impact;
        [SerializeField, Min(0.1f)] private float chargeSeconds = 3f;
        [SerializeField, Min(1f)] private float maxMultiplier = 2f;

        private TowerSync _sync;
        private Transform _source;
        private int _targetId;
        private float _lockTime;
        private HealthController _target;
        private Collider _collider;

        private float Charge => Mathf.Clamp01((Time.time - _lockTime) / chargeSeconds);
        public float DamageMultiplier => _targetId == 0 ? 1f : Mathf.Lerp(1f, maxMultiplier, Charge);

        private void Awake()
        {
            _sync = GetComponent<TowerSync>();
            _source = GetComponent<TowerController>().FirePoint;
        }

        public void Track(int id)
        {
            if(id == _targetId) return;
            _targetId = id;
            _lockTime = Time.time;
            _target = null;
            _collider = null;
        }

        private void LateUpdate()
        {
            // Only the host applies hits. Every client draws the beam from the existing target ID.
            Track(_sync.TargetEntityID);
            if(_targetId != 0 && _target == null)
            {
                var root = EntityRegistry.GetTransform(_targetId);
                if(root != null)
                {
                    _target = root.GetComponentInParent<HealthController>();
                    _collider = root.GetComponentInChildren<Collider>();
                }
            }

            if(_target == null || !_target.isActiveAndEnabled || _target.IsDead || _target.EntityID != _targetId)
            {
                SetVisible(false);
                return;
            }

            Vector3 end = _collider != null && _collider.enabled
                ? _collider.bounds.center : _target.transform.position + Vector3.up;
            Draw(_source.position, end, Charge);
        }

        private void Draw(Vector3 start, Vector3 end, float charge)
        {
            impact.position = end;
            SetVisible(true);
            float width = Mathf.Lerp(0.045f, 0.13f, charge);
            core.SetPosition(0, start);
            core.SetPosition(1, end);
            halo.SetPosition(0, start);
            halo.SetPosition(1, end);
            core.widthMultiplier = width;
            halo.widthMultiplier = width * (3.5f + 0.25f * Mathf.Sin(Time.time * 16f));
        }

        private void SetVisible(bool visible)
        {
            if(core.enabled == visible) return;
            core.enabled = halo.enabled = visible;
            impact.gameObject.SetActive(visible);
        }

        private void OnDisable()
        {
            Track(0);
            if(core != null) SetVisible(false);
        }
    }
}
