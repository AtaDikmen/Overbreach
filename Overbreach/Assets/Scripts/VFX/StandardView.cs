using System.Collections.Generic;
using Enums;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFX
{
    // One mesh for the scorched ground, flame curtains, staff and split-tail pennant.
    public sealed class StandardView : MonoBehaviour
    {
        private Mesh     _mesh;
        private Material _material;
        private float    _born, _duration;

        public static StandardView Create(Vector3 center, float radius, Team team, float duration)
        {
            var view = new GameObject("Burning Standard").AddComponent<StandardView>();
            view.transform.position = center + Vector3.up * 0.07f;
            view._born              = Time.time;
            view._duration          = duration;
            view.Build(radius, team);
            Destroy(view.gameObject, duration);
            return view;
        }

        private void Build(float radius, Team team)
        {
            var points    = new List<Vector3>();
            var uv        = new List<Vector3>();
            var triangles = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int kind, float u0 = 0, float u1 = 1)
            {
                int i = points.Count;
                points.Add(a);
                points.Add(b);
                points.Add(c);
                points.Add(d);
                uv.Add(new Vector3(u0, 0, kind));
                uv.Add(new Vector3(u1, 0, kind));
                uv.Add(new Vector3(u1, 1, kind));
                uv.Add(new Vector3(u0, 1, kind));
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            var x = Vector3.right * radius;
            var z = Vector3.forward * radius;
            Quad(-x - z, x - z, x + z, z - x, 0);
            for(int i = 0; i < 48; i++)
            {
                float u = i / 48f, v = (i + 1) / 48f;
                var   a = Quaternion.Euler(0, u * 360, 0) * z;
                var   b = Quaternion.Euler(0, v * 360, 0) * z;
                foreach(float scale in new[] { 0.52f, 0.96f })
                    Quad(a * scale, b * scale, b * scale + Vector3.up, a * scale + Vector3.up, 1, u, v);
            }
            for(int i = 0; i < 8; i++)
            {
                var a = Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 0.065f;
                var b = Quaternion.Euler(0, (i + 1) * 45, 0) * Vector3.forward * 0.065f;
                Quad(a, b, b + Vector3.up * 4, a + Vector3.up * 4, 2);
                Quad(a * 2 + Vector3.up * 4, b * 2 + Vector3.up * 4, Vector3.up * 4.5f, Vector3.up * 4.5f, 2);
            }
            for(int i = 0; i < 18; i++)
            {
                float u = i / 18f, v = (i + 1) / 18f;
                var   a = new Vector3(2 * u, 2.42f, 0);
                var   b = new Vector3(2 * v, 2.42f, 0);
                Quad(a, b, b + Vector3.up * 1.5f, a + Vector3.up * 1.5f, 3, u, v);
            }
            _mesh = new Mesh { name = "Ember standard" };
            _mesh.SetVertices(points);
            _mesh.SetUVs(0, uv);
            _mesh.SetTriangles(triangles, 0);
            _mesh.bounds                                     = new Bounds(Vector3.up * 4, new Vector3(radius * 2, 18, radius * 2));
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            _material                  = new Material(Resources.Load<Shader>("BurningStandard"));
            _material.SetColor("_Cloth", team == Team.Blue ? new Color(0.035f, 0.28f, 0.95f) : new Color(0.95f, 0.045f, 0.015f));
            renderer.sharedMaterial = _material;
            Update();
        }

        private void Update()
        {
            float age  = Time.time - _born;
            float drop = _duration > 4.7f ? Mathf.Max(0, 1 - age / 0.19f) : 0;
            _material.SetFloat("_Drop", 7 * drop * drop);
            _material.SetFloat("_Fade", Mathf.Clamp01((_duration - age) * 3));
        }

        private void OnDestroy()
        {
            Destroy(_material);
            Destroy(_mesh);
        }
    }
}
