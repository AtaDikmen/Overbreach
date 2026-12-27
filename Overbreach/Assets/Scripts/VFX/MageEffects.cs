using System.Collections.Generic;
using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using UnityEngine;

namespace VFX
{
    // One dynamic mesh per caster. Effects are scoped to their caster, not shared between mages.
    public sealed class MageEffects : MonoBehaviour
    {
        [SerializeField] private Transform                         leftHand, rightHand;
        [SerializeField] private MeshFilter                        surface;
        private                  HealthController                  _health;
        private                  Mesh                              _mesh;
        private readonly         List<Vector3>                     _vertices = new(2048);
        private readonly         List<Color>                       _colors   = new(2048);
        private readonly         List<int>                         _indices  = new(3072);
        private readonly         List<Vector2>                     _uv       = new(2048);
        private readonly         List<Rune>                        _runes    = new();
        private readonly         List<(Vector3 point, float time)> _trail    = new(48);
        private                  Vector3                           _right, _up, _zone, _origin;
        private                  Matrix4x4                         _local;
        private                  float                             _zoneEnd, _zoneRadius, _leapEnd, _leapDuration;
        private readonly static  Color                             Azure  = new(.12f, 1.2f, 2f);
        private readonly static  Color                             Violet = new(.8f, .24f, 2.2f);
        private readonly static  Color                             Gold   = new(2f, .86f, .12f);

        private struct Rune
        {
            public int       Id, Count;
            public Transform Target;
            public float     Start, End;
            public bool      Burst;
        }

        private void Awake()
        {
            _health = GetComponent<HealthController>();
            _mesh   = new Mesh { name = "Mage sigils" };
            _mesh.MarkDynamic();
            surface.sharedMesh = _mesh;
        }

        private void OnDestroy()
        {
            if(_mesh) Destroy(_mesh);
        }

        private void OnDisable()
        {
            _trail.Clear();
            _runes.Clear();
            _zoneEnd = _leapEnd = 0;
            if(_mesh) _mesh.Clear();
        }

        internal void Play(VfxType type, Vector3 position, int id, Vector3 data)
        {
            if(type == VfxType.MeteorShower)
            {
                _zone       = position + Vector3.up * .065f;
                _zoneRadius = data.x;
                _zoneEnd    = Time.time + data.y;
                return;
            }
            if(type == VfxType.MageLeap)
            {
                _origin       = position;
                _leapDuration = data.x;
                _leapEnd      = Time.time + data.x;
                _trail.Clear();
                _trail.Add((position, Time.time));
                return;
            }
            for(int i = _runes.Count - 1; i >= 0; --i)
                if(_runes[i].Id == id && !_runes[i].Burst)
                    _runes.RemoveAt(i);
            if(data.x <= 0) return;
            var target = EntityRegistry.GetTransform(id);
            if(!target) return;
            bool burst = type == VfxType.Skill_Detonation;
            _runes.Add(new Rune
                       {
                           Id    = id, Count      = Mathf.Clamp(Mathf.RoundToInt(data.x), 1, 15), Target = target,
                           Start = Time.time, End = Time.time + (burst ? .48f : data.y), Burst           = burst
                       });
        }

        private void Stroke(Vector3 a, Vector3 b, Vector3 width, Color color, float alpha)
        {
            int n = _vertices.Count;
            _vertices.Add(_local.MultiplyPoint3x4(a - width));
            _vertices.Add(_local.MultiplyPoint3x4(a + width));
            _vertices.Add(_local.MultiplyPoint3x4(b - width));
            _vertices.Add(_local.MultiplyPoint3x4(b + width));
            color.a = Mathf.Clamp01(alpha);
            for(int k = 0; k < 4; k++) _colors.Add(color);
            _uv.Add(new(0, .35f));
            _uv.Add(new(0, .65f));
            _uv.Add(new(1, .35f));
            _uv.Add(new(1, .65f));
            _indices.Add(n);
            _indices.Add(n + 1);
            _indices.Add(n + 2);
            _indices.Add(n + 2);
            _indices.Add(n + 1);
            _indices.Add(n + 3);
        }

        private static Vector3 Radial(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));

        private void Arc(Vector3 p, float radius, float angle, float sweep, int segments, float width, Color c, float alpha)
        {
            var a = Radial(angle);
            for(int i = 1; i <= segments; ++i)
            {
                var b = Radial(angle + sweep * i / segments);
                Stroke(p + a * radius, p + b * radius, (a + b) * (.5f * width), c, alpha);
                a = b;
            }
        }

        private void Star(Vector3 p, float size, Color color, float alpha)
        {
            var x = _right * size;
            var y = _up * size;
            Stroke(p - y, p + y, x * .085f, color, alpha);
            Stroke(p - x * .62f, p + x * .62f, y * .08f, color, alpha);
            Stroke(p - (x + y) * .19f, p + (x + y) * .19f, (x - y) * .19f, color, alpha);
        }

        private void Hand(Vector3 p, float t, int side)
        {
            for(int i = 0; i < 8; i++)
            {
                float k     = Mathf.Repeat(t * .72f + i * .375f + i * .047f, 1);
                var   dir   = Radial((t * 3f + i * 2.4f) * side);
                var   point = p + dir * (.105f + .05f * k) + Vector3.up * (k * .36f - .09f);
                Star(point, .023f + .012f * (i % 3), i % 3 == 0 ? Gold : Azure, Mathf.Sin(k * Mathf.PI));
            }
            Arc(p, .112f, t * side * 4, 3.7f, 15, .008f, Violet, .9f);
            Star(p, .079f, Azure, .85f);
        }

        private void DrawRune(Vector3 p, int count, float age, bool burst)
        {
            float power           = count / 15f;
            var   color           = Color.Lerp(Azure, Violet, Mathf.Min(1, power * 2));
            if(count >= 10) color = Color.Lerp(Violet, Gold, (count - 9) / 6f);
            if(burst)
            {
                float t    = age / .48f;
                float size = (.88f + power * .55f) * (1 - (1 - t) * (1 - t));
                Arc(p, size, 0, 2 * Mathf.PI, 40, .048f, color, 1 - t);
                for(int i = 0; i < 12; i++)
                {
                    var dir = Radial(i * Mathf.PI / 6) + Vector3.up * ((i % 3) - 1) * .64f;
                    Stroke(p + dir * size * .66f, p + dir * size, _right * .026f, i % 2 == 0 ? Gold : color, 1 - t);
                    Star(p + dir * size, (1 - t) * .16f, color, 1 - t);
                }
                Star(p, .66f * (1 - t), Gold, 1 - t);
                return;
            }
            float r     = .51f + .11f * power;
            float flash = Mathf.Clamp01(1 - age * 4);
            Arc(p, r, 0, Mathf.PI * 2, 40, .012f + .012f * power, color, .58f);
            for(int i = 0; i < count; i++)
            {
                float angle = Time.time * 1.6f + i * Mathf.PI * 2 / count;
                var   d     = Radial(angle);
                var   point = p + d * r;
                float view  = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(_right, _up)));
                float size  = Mathf.Lerp(1f, .76f, power) * (.52f + .48f * view);
                var   w     = _right * (.065f * size);
                var   dy    = _up * ((.115f + .065f * flash) * size);
                var   edge  = _right * (.014f * size);
                Stroke(point - dy, point + w, edge, color, 1);
                Stroke(point - dy, point - w, edge, color, 1);
                Stroke(point + dy, point + w, edge, color, 1);
                Stroke(point + dy, point - w, edge, color, 1);
                Star(point, .058f * size, color, 1);
            }
        }
        private void Leap(float now)
        {
            if(now < _leapEnd) _trail.Add((transform.position, now));
            while(_trail.Count > 0 && now - _trail[0].time > .27f) _trail.RemoveAt(0);
            if(_trail.Count == 0) return;
            float age    = now - _leapEnd + _leapDuration;
            var   ground = _origin - Vector3.up * .91f;
            if(age < .36f)
                Arc(ground, .44f + age * 3.5f, 0, 2 * Mathf.PI, 48, .048f, Violet, 1 - age / .36f);
            for(int i = 1; i < _trail.Count; i++)
            {
                float k    = Mathf.Clamp01(1 - (now - _trail[i].time) / .27f);
                var   axis = Vector3.Cross((_trail[i].point - _trail[i - 1].point).normalized, Vector3.up);
                for(int side = -1; side <= 1; side += 2)
                {
                    var offset = axis * (side * .28f);
                    var end    = _trail[i].point + offset;
                    Stroke(_trail[i - 1].point + offset, end, Vector3.up * (k * .088f), side > 0 ? Azure : Violet, k);
                    if(i % 4 == 0) Star(end - Vector3.up * .16f, .06f, Gold, k);
                }
            }
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            RenderEffects(Time.time, camera ? camera.transform : transform);
        }

        private void RenderEffects(float now, Transform view)
        {
            _vertices.Clear();
            _colors.Clear();
            _uv.Clear();
            _indices.Clear();
            _local = surface.transform.worldToLocalMatrix;
            _right = view.right;
            _up    = view.up;
            if(!_health || !_health.IsDead)
            {
                Hand(leftHand.position, now, -1);
                Hand(rightHand.position, now, 1);
                Leap(now);
            }
            if(now < _zoneEnd)
            {
                float fade = Mathf.Clamp01((_zoneEnd - now) * 3);
                Arc(_zone, _zoneRadius, 0, 2 * Mathf.PI, 96, .036f, Violet, fade);
                for(int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6f;
                    Arc(_zone, _zoneRadius - .19f, angle + .05f, .42f, 8, .022f, Gold, fade);
                    var d = Radial(angle);
                    Stroke(_zone + d * (_zoneRadius - .36f), _zone + d * _zoneRadius, Radial(angle + Mathf.PI / 2) * .05f, Gold, fade);
                }
            }
            for(int i = _runes.Count - 1; i >= 0; i--)
            {
                var rune = _runes[i];
                if(!rune.Target || now >= rune.End || !EntityRegistry.IsAlive(rune.Id))
                {
                    _runes.RemoveAt(i);
                    continue;
                }
                if(rune.Target.TryGetComponent<AssassinCombat>(out var assassin) && assassin.Hidden) continue;
                var center                                                    = rune.Target.position;
                if(!rune.Target.TryGetComponent<CharacterCore>(out _)) center += Vector3.up * .85f;
                DrawRune(center, rune.Count, now - rune.Start, rune.Burst);
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uv);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
        }
    }
}
