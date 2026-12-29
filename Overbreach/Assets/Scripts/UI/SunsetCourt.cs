using UnityEngine;
using UnityEngine.Rendering;

namespace UI
{
    // All lights and particles belong to the menu scene. No gameplay prefabs are modified.
    internal sealed class SunsetCourt
    {
        private readonly Material    _motes, _surface;
        private readonly Mesh        _fire,  _shadow;
        private          Mesh        _dial;
        private readonly Mesh[]      _rings  = new Mesh[2];
        private readonly Transform[] _flames = new Transform[6];
        private readonly Transform   _root;
        private readonly Vector3     _floor;
        private readonly Light       _left, _right, _rim;

        public SunsetCourt(Transform parent, GameObject torch, Shader shader, Vector3 floor)
        {
            _root = new GameObject("Sunset court").transform;
            _root.SetParent(parent, false);
            _root.position = _floor = floor;
            _motes         = new Material(shader) { name = "Sunset motes" };
            _surface       = new Material(shader) { name = "Court details" };
            _surface.SetFloat("_Solid", 1);
            _fire   = FlameMesh();
            _shadow = ShadowMesh();
            _left   = Sconce(torch, new Vector3(-2.04f, 0, .86f), 0);
            _right  = Sconce(torch, new Vector3(.76f, 0, .82f), 3);
            _rim    = Lamp(_root, new Vector3(-.25f, 1.72f, 1.06f), new Color(1f, .53f, .24f), 3.6f, 5f);
            Stream(_root, new Vector3(-.8f, .55f, 0), new Color(1, .57f, .18f, .82f), 1.85f, 8, 3.2f, .043f, .42f);
        }

        private Light Sconce(GameObject torch, Vector3 offset, int start)
        {
            var post = Object.Instantiate(torch, _root);
            post.transform.localPosition = offset;
            post.transform.localScale    = Vector3.one * 3.56f;
            var tip = offset + Vector3.up * .96f;
            for(int i = 0; i < 3; i++)
            {
                var flame = Detail(_root, _fire);
                flame.localPosition = tip + new Vector3((i - 1) * .058f, -.098f, -.04f);
                _flames[start + i]  = flame;
            }
            Stream(_root, tip, new Color(1, .29f, .035f, .84f), .062f, 44, .49f, .27f, .66f);
            Stream(_root, tip, new Color(1, .78f, .18f, .9f), .038f, 32, .32f, .19f, .47f);
            Stream(_root, tip, new Color(1, .52f, .08f), .075f, 13, 1.38f, .046f, .67f);
            return Lamp(_root, tip + Vector3.up * .11f, new Color(1, .38f, .09f), 2.8f, 3f);
        }

        private static Light Lamp(Transform parent, Vector3 offset, Color color, float range, float intensity)
        {
            var lamp = new GameObject("Edge light").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = offset;
            lamp.type                    = LightType.Point;
            lamp.shadows                 = LightShadows.None;
            lamp.color                   = color;
            lamp.range                   = range;
            lamp.intensity               = intensity;
            return lamp;
        }

        public void AddContactShadow(Transform actor)
        {
            var contact = Detail(actor, _shadow);
            contact.localPosition = Vector3.up * .018f;
        }

        public void Tick(float time, Vector3 anchor)
        {
            for(int i = 0; i < _flames.Length; i++)
            {
                float t      = time * 7 + i * 4.3f;
                float height = i % 3 == 1 ? .41f : .24f;
                _flames[i].localScale    = new Vector3(.085f, height * (1 + .14f * Mathf.Sin(t) + .09f * Mathf.Sin(2.3f * t)), .084f);
                _flames[i].localRotation = Quaternion.Euler(3 * Mathf.Cos(t), t * 8, 8 + 6 * Mathf.Sin(t));
            }
            _left.intensity         = 2.6f + Mathf.PerlinNoise(time * 6, 1) * 1.7f;
            _right.intensity        = 2.6f + Mathf.PerlinNoise(3, time * 5) * 1.7f;
            _rim.transform.position = anchor + new Vector3(-.34f, 1.69f, .9f);
        }

        private void Stream(Transform parent, Vector3 local, Color color, float radius, float rate, float life, float size, float rise)
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.useUnscaledTime = true;
            main.maxParticles    = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed      = rise * .2f;
            main.startSize       = new ParticleSystem.MinMaxCurve(size * .52f, size);
            main.startLifetime   = new ParticleSystem.MinMaxCurve(life * .68f, life);
            main.startColor      = color;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius    = radius;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var motion = ps.velocityOverLifetime;
            motion.enabled = true;
            motion.space   = ParticleSystemSimulationSpace.World;
            motion.y       = rise;
            motion.x       = -.19f * rise;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, .18f), new Keyframe(.18f, 1), new Keyframe(1, 0)));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial    = _motes;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        private Transform Detail(Transform parent, Mesh mesh)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial    = _surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private static Mesh FlameMesh()
        {
            var mesh     = new Mesh { name = "Flame" };
            var vertices = new Vector3[7];
            var colors   = new Color[7];
            var indices  = new int[30];
            vertices[0] = Vector3.zero;
            vertices[6] = new Vector3(.42f, 1, .15f);
            colors[0]   = new Color(1, .88f, .24f);
            colors[6]   = new Color(1, .018f, .001f, .9f);
            for(int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * .4f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), .35f, Mathf.Sin(angle));
                colors[i + 1]   = new Color(1, .16f + .065f * (i % 2), .006f);
                int j = i * 6;
                indices[j]     = 0;
                indices[j + 1] = i + 1;
                indices[j + 2] = (i + 1) % 5 + 1;
                indices[j + 3] = 6;
                indices[j + 4] = (i + 1) % 5 + 1;
                indices[j + 5] = i + 1;
            }
            mesh.vertices  = vertices;
            mesh.colors    = colors;
            mesh.triangles = indices;
            return mesh;
        }

        private static Mesh ShadowMesh()
        {
            var mesh     = new Mesh { name = "Contact shadow" };
            var vertices = new Vector3[25];
            var colors   = new Color[25];
            var indices  = new int[72];
            colors[0] = new Color(.01f, .005f, .02f, .86f);
            for(int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI / 12;
                vertices[i + 1]    = new Vector3(.73f * Mathf.Cos(angle), 0, .46f * Mathf.Sin(angle));
                indices[i * 3 + 1] = i + 1;
                indices[i * 3 + 2] = (i + 1) % 24 + 1;
            }
            mesh.vertices  = vertices;
            mesh.colors    = colors;
            mesh.triangles = indices;
            return mesh;
        }

        public Transform CreateDial(Transform table)
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var colors   = new System.Collections.Generic.List<Color>();
            var indices  = new System.Collections.Generic.List<int>();
            Vector3 Polar(float angle, float r) => new Vector3(Mathf.Sin(angle) * r, .012f, Mathf.Cos(angle) * r);

            void Inlay(float a, float b, float inner, float outer, Color color)
            {
                int i = vertices.Count;
                vertices.Add(Polar(a, inner));
                vertices.Add(Polar(b, inner));
                vertices.Add(Polar(b, outer));
                vertices.Add(Polar(a, outer));
                for(int k = 0; k < 4; k++) colors.Add(color);
                indices.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            const float step   = Mathf.PI * 2 / 96;
            var         gold   = new Color(1, .57f, .16f, .92f);
            var         bronze = new Color(.43f, .21f, .06f, .78f);
            for(int i = 0; i < 96; i++)
            {
                float a = i * step;
                Inlay(a, a + step, .45f, .461f, gold);
                Inlay(a, a + step, .358f, .365f, bronze);
                bool  major = i % 8 == 0;
                float half  = major ? .016f : .008f;
                Inlay(a - half, a + half, major ? .36f : .41f, .446f, major ? gold : bronze);
            }
            _dial = new Mesh { name = "Brass turntable" };
            _dial.SetVertices(vertices);
            _dial.SetColors(colors);
            _dial.SetTriangles(indices, 0);
            return Detail(table, _dial);
        }

        public void SetLobby(bool lobby)
        {
            _root.position = lobby ? _floor - Vector3.right * .24f : _floor;
        }

        public void AddTeamRing(Transform actor, bool blue)
        {
            int index = blue ? 0 : 1;
            if(!_rings[index])
            {
                const int count     = 64;
                var       vertices  = new Vector3[count * 2];
                var       colors    = new Color[count * 2];
                var       triangles = new int[count * 6];
                Color     color     = blue ? new Color(.025f, .34f, 1f, 1f) : new Color(1f, .055f, .02f, 1f);
                for(int i = 0; i < count; i++)
                {
                    float angle  = i * Mathf.PI * 2 / count;
                    var   radius = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    int   a      = i * 2, b = (a + 2) % vertices.Length;
                    vertices[a]     = radius * .52f;
                    vertices[a + 1] = radius * .55f;
                    colors[a]       = colors[a + 1] = color;
                    int t                           = i * 6;
                    triangles[t]     = a;
                    triangles[t + 1] = b;
                    triangles[t + 2] = b + 1;
                    triangles[t + 3] = a;
                    triangles[t + 4] = b + 1;
                    triangles[t + 5] = a + 1;
                }
                _rings[index] = new Mesh { name = "Team circle", vertices = vertices, colors = colors, triangles = triangles };
            }
            Detail(actor, _rings[index]).localPosition = Vector3.up * .033f;
        }

        public void Dispose()
        {
            Object.Destroy(_motes);
            Object.Destroy(_surface);
            Object.Destroy(_fire);
            Object.Destroy(_shadow);
            if(_dial) Object.Destroy(_dial);
            foreach(var mesh in _rings)
                if(mesh)
                    Object.Destroy(mesh);
        }
    }
}
