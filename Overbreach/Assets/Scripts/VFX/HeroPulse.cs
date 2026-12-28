using UnityEngine;

namespace VFX
{
    // Short lived world-space arcs. Each client draws the same pulse from one VFX event.
    public sealed class HeroPulse : MonoBehaviour
    {
        private Material _material;
        private float    _start, _duration, _radius;
        private Color    _color;
        private bool     _collapse;
        private bool     _vertical;

        public static void Wave(Vector3 center, Quaternion facing, float radius, float halfAngle, bool spectral)
        {
            var color = spectral ? new Color(0.25f, 0.86f, 1f) : new Color(1f, 0.41f, 0.065f);
            var pulse = Create(center + Vector3.down * 0.93f, facing, color, radius, 0.46f);
            pulse.Arc(halfAngle, 1, 0, 0.34f);
            pulse.Arc(halfAngle, 0.83f, 0.06f, 0.11f);
            pulse.Arc(halfAngle, 0.96f, 0.24f, 0.09f);
            if(halfAngle >= 180) return;
            foreach(float sign in new[] { -1f, 1f })
            {
                var edge = Quaternion.Euler(0, sign * halfAngle, 0) * Vector3.forward;
                pulse.Line(new[] { edge * 0.06f, edge }, 0.1f);
            }
        }

        public static void RiftImpact(Vector3 point, Quaternion rotation)
        {
            var view          = Camera.main;
            if(view) rotation = view.transform.rotation;
            var pulse         = Create(point, rotation, new Color(.16f, .73f, 1f), .72f, .31f);
            pulse._vertical = true;
            for(int layer = 0; layer < 2; layer++)
            {
                var hex = new Vector3[7];
                for(int i = 0; i <= 6; i++)
                    hex[i] = Quaternion.Euler(0, 0, i * 60 + layer * 30) * Vector3.up * (1 - .28f * layer);
                pulse.Line(hex, layer == 0 ? .065f : .035f);
            }
        }

        public static void Ignite(Transform victim)
        {
            var pulse = Create(victim.position, Quaternion.identity, new Color(1f, 0.48f, 0.06f), 0.95f, 0.55f);
            pulse.transform.SetParent(victim, true);
            for(int i = 0; i < 8; ++i)
            {
                var v = Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
                pulse.Line(new[] { v * 0.6f - Vector3.up * 0.5f, v + Vector3.up * (0.45f + 0.28f * (i % 3)) }, 0.16f);
            }
        }

        public static void TowerShield(Bounds bounds)
        {
            var camera = Camera.main;
            if(!camera) return;
            var   rotation = camera.transform.rotation;
            float depth    = bounds.extents.magnitude;
            var   center   = bounds.center - camera.transform.forward * depth;
            var   pulse    = Create(center, rotation, new Color(.36f, .86f, 1f), 1.5f, .42f);
            pulse._vertical = true;
            Vector3[] crest =
            {
                new(0, .94f), new(.78f, .63f), new(.7f, -.22f), new(.44f, -.66f),
                new(0, -1), new(-.44f, -.66f), new(-.7f, -.22f), new(-.78f, .63f), new(0, .94f)
            };
            pulse.Line(crest, .18f);
            for(int i = 0; i < crest.Length; i++) crest[i] *= .76f;
            pulse.Line(crest, .065f);
            pulse.Line(new[] { Vector3.up * .48f, Vector3.down * .5f }, .13f);
        }

        public static void Transit(Vector3 from, Vector3 to, bool gate)
        {
            var tint  = gate ? new Color(0.72f, 0.36f, 1) : new Color(0.16f, 0.92f, 1);
            var start = Create(from, Quaternion.identity, tint, 1.45f, 0.36f);
            start._collapse = true;
            var finish = Create(to, Quaternion.identity, tint, gate ? 2.25f : 1.65f, 0.46f);
            foreach(var pulse in new[] { start, finish })
            {
                pulse.Arc(180, 1, -0.86f, 0.18f);
                pulse.Arc(180, 0.78f, -0.24f, 0.1f);
                pulse.Arc(180, 0.52f, 0.42f, 0.08f);
                for(int i = 0; i < 12; ++i)
                {
                    var v = Quaternion.Euler(0, i * 30, 0) * Vector3.forward * 0.84f;
                    pulse.Line(new[] { v + Vector3.down * 0.85f, v * 0.42f + Vector3.up * (0.65f + i % 3 * 0.23f) }, 0.065f);
                }
            }
            // Portals can span the whole map. Only blink draws connecting streaks.
            if(gate) return;
            var trail = Create(from, Quaternion.identity, tint, 1, 0.25f);
            var side  = Vector3.Cross(Vector3.up, (to - from).normalized);
            for(int i = -1; i <= 1; ++i)
            {
                var offset = side * (i * 0.36f) + Vector3.up * (i * 0.32f);
                trail.Line(new[] { offset, (to - from) * 0.5f + offset * 1.5f, to - from + offset }, 0.15f);
            }
        }

        private static HeroPulse Create(Vector3 pos, Quaternion rotation, Color color, float radius, float duration)
        {
            var pulse = new GameObject("Skill pulse").AddComponent<HeroPulse>();
            pulse.transform.SetPositionAndRotation(pos, rotation);
            pulse._material = new Material(Resources.Load<Shader>("CombatFeedback"));
            pulse._material.SetFloat("_Shape", 3f);
            pulse._material.SetColor("_Tint", color);
            pulse._color    = color;
            pulse._radius   = radius;
            pulse._duration = duration;
            pulse._start    = Time.time;
            pulse.Update();
            return pulse;
        }

        private void Arc(float angle, float radius, float y, float width)
        {
            var points = new Vector3[49];
            for(int i = 0; i < points.Length; ++i)
                points[i] = Quaternion.Euler(0, Mathf.Lerp(-angle, angle, i / 48f), 0) * Vector3.forward * radius + Vector3.up * y;
            Line(points, width);
        }

        private void Line(Vector3[] points, float width)
        {
            var line = new GameObject("Arc").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial    = _material;
            line.useWorldSpace     = false;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows    = false;
            line.positionCount     = points.Length;
            line.widthMultiplier   = width;
            line.SetPositions(points);
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - _start) / _duration);
            if(t >= 1)
            {
                Destroy(gameObject);
                return;
            }
            float r = _radius == 1 ? 1 : _radius * (_collapse ? 1 - t * t : 1 - 0.94f * (1 - t) * (1 - t));
            transform.localScale = _vertical ? Vector3.one * r : new Vector3(r, 1, r);
            _color.a             = 1 - t * t;
            _material.SetColor("_Tint", _color);
        }

        private void OnDestroy() => Destroy(_material);
    }
}
