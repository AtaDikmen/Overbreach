using System.Collections.Generic;
using UnityEngine;

namespace VFX
{
    // A single dynamic mesh per pooled effect. All measurements are in world units.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class EngineerPulse : MonoBehaviour
    {
        [SerializeField] private bool          jet;
        private readonly         List<Vector3> _vertices = new(2400);
        private readonly         List<Color>   _colors   = new(2400);
        private readonly         List<Vector2> _uv       = new(2400);
        private readonly         List<int>     _indices  = new(3600);
        private                  Mesh          _mesh;
        private                  float         _start;
        private readonly static  Color         Blue = new(.04f, 1.6f, 2.4f);
        private readonly static  Color         Gold = new(2.5f, .75f, .06f);
        private readonly static  Color         Mint = new(.24f, 2f, 1.06f);

        private void Awake()
        {
            _mesh = new Mesh { name = "Engineer pulse" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        private void OnEnable() => _start = Time.time;
        private void OnDestroy()
        {
            if(_mesh) Destroy(_mesh);
        }

        private void LateUpdate() => Draw(Mathf.Clamp01((Time.time - _start) / (jet ? .38f : 1.5f)));

        private static Vector3 Radial(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));

        private void Strip(Vector3 a, Vector3 b, Vector3 side, Color c, float opacity)
        {
            Quad(a, b, side, side, c, opacity);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 left, Vector3 right, Color c, float opacity)
        {
            int n = _vertices.Count;
            _vertices.Add(a - left);
            _vertices.Add(a + left);
            _vertices.Add(b - right);
            _vertices.Add(b + right);
            c.a = Mathf.Clamp01(opacity);
            for(int i = 0; i < 4; ++i) _colors.Add(c);
            _uv.Add(new(0, .34f));
            _uv.Add(new(0, .66f));
            _uv.Add(new(1, .34f));
            _uv.Add(new(1, .66f));
            _indices.Add(n);
            _indices.Add(n + 1);
            _indices.Add(n + 2);
            _indices.Add(n + 2);
            _indices.Add(n + 1);
            _indices.Add(n + 3);
        }

        private void Arc(float start, float sweep, float radius, float width, Color color, float alpha, int count)
        {
            Vector3 a = Radial(start);
            for(int i = 1; i <= count; ++i)
            {
                Vector3 b = Radial(start + sweep * i / count);
                Quad(a * radius, b * radius, a * width, b * width, color, alpha);
                a = b;
            }
        }

        private void Draw(float t)
        {
            _vertices.Clear();
            _colors.Clear();
            _indices.Clear();
            _uv.Clear();
            const float turn     = Mathf.PI * 2;
            float       fade     = 1f - Mathf.SmoothStep(0, 1, (t - .53f) / .47f);
            float       expand   = 1 - Mathf.Pow(1 - Mathf.Min(1, t * (jet ? 1 : 3)), 3);
            float       radius   = jet ? 1.85f : 5;
            float       wave     = radius * expand;
            float       strength = jet ? 1 - t : Mathf.Clamp01(1 - t * 2.8f);
            Arc(0, turn, wave, Mathf.Min(wave, .18f), jet ? Gold : Blue, strength, 64);
            Arc(0, turn, wave * .86f, .045f, Color.white, strength, 64);
            var camera = Camera.main;
            var right  = camera ? camera.transform.right : Vector3.right;
            var up     = camera ? camera.transform.up : Vector3.up;
            if(!jet)
            {
                Arc(0, turn, 4.95f, .05f, Blue, fade, 96);
                for(int i = 0; i < 12; i++)
                {
                    float angle = i * turn / 12;
                    Arc(angle + t * .6f, .37f, 4.65f, .085f, i % 3 == 0 ? Gold : Blue, fade, 8);
                    Arc(angle - t, turn / 12, 1.2f, .13f, Gold, fade, 5);
                    var d = Radial(angle - t);
                    Strip(d * 1.18f, d * 1.56f, Radial(angle - t + Mathf.PI / 2) * .13f, Gold, fade);
                    if(i % 2 != 0) continue;
                    float rise = Mathf.Clamp01((t - .035f * (i % 5)) * 1.25f);
                    var   p    = Radial(angle) * 3.45f + Vector3.up * (.2f + rise * 1.75f);
                    float glow = Mathf.Sin(rise * Mathf.PI) * fade;
                    Strip(p - right * .29f, p + right * .29f, up * .092f, Mint, glow);
                    Strip(p - up * .29f, p + up * .29f, right * .092f, Mint, glow);
                }
                Strip(Vector3.left * .72f, Vector3.right * .72f, Vector3.forward * .19f, Mint, fade);
                Strip(Vector3.back * .72f, Vector3.forward * .72f, Vector3.right * .19f, Mint, fade);
            }
            for(int i = 0; i < 32; ++i)
            {
                var   d     = Radial(i * 2.4f);
                float age   = Mathf.Clamp01(t * (jet ? 1 : 1.7f) - (i % 4) * .045f);
                float speed = (.32f + (i % 7) * .095f) * radius;

                Vector3 Spark(float x) => d * (.12f + speed * x) + Vector3.up *
                    (x * (1 - x) * (jet ? 2 : 4) * (1 + i % 3 * .42f));

                Strip(Spark(age), Spark(Mathf.Min(1, age + .09f)), right * .035f,
                    i % 3 == 0 ? Blue : Gold, 1 - age);
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_indices, 0);
        }
    }
}
