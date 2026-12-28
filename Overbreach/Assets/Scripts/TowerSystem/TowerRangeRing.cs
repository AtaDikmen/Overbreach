using UnityEngine;
using UnityEngine.Rendering;

namespace TowerSystem
{
    internal sealed class TowerRangeRing
    {
        private const    int          Segments = 96;
        private readonly LineRenderer _line;
        private readonly Material     _material;
        private          float        _radius;

        internal TowerRangeRing(Transform tower)
        {
            var root = new GameObject("Enemy tower range");
            root.transform.SetParent(tower, false);
            root.transform.rotation = Quaternion.Euler(90, 0, 0);
            _line                   = root.AddComponent<LineRenderer>();
            _line.loop              = true;
            _line.useWorldSpace     = true;
            _line.alignment         = LineAlignment.TransformZ;
            _line.positionCount     = Segments;
            _line.widthMultiplier   = .16f;
            _line.shadowCastingMode = ShadowCastingMode.Off;
            _line.receiveShadows    = false;
            _material               = new Material(Resources.Load<Shader>("CombatFeedback"));
            _material.SetFloat("_Shape", 3f);
            _line.sharedMaterial = _material;
        }

        internal void Show(float radius, float distance, bool outside)
        {
            if(!Mathf.Approximately(_radius, radius)) Build(radius);
            float fade = 1f - Mathf.InverseLerp(radius + 6, radius + 10, distance);
            _material.SetColor("_Tint", new Color(1f, .055f, .04f, fade * (outside ? .72f : 1f)));
            _line.enabled = true;
        }

        private void Build(float radius)
        {
            _radius = radius;
            var center = _line.transform.position;
            int ground = LayerMask.GetMask("Ground");
            for(int i = 0; i < Segments; i++)
            {
                float angle = 2 * Mathf.PI * i / Segments;
                var   point = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                if(Physics.Raycast(point + Vector3.up * 6, Vector3.down, out var hit, 12, ground,
                       QueryTriggerInteraction.Ignore)) point.y = hit.point.y;
                _line.SetPosition(i, point + Vector3.up * .075f);
            }
        }

        internal void Hide()    => _line.enabled = false;
        internal void Dispose() => Object.Destroy(_material);
    }
}
