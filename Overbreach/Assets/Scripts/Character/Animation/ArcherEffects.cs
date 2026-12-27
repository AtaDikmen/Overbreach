using Enums;
using UnityEngine;
using UnityEngine.Rendering;

namespace Character.Animation
{
    // Draw after the spine correction and before ProjectileAim samples the hand.
    [DefaultExecutionOrder(500)]
    public sealed class ArcherEffects : MonoBehaviour
    {
        private readonly static Color Jade = new(.07f, 2f, 1.14f);
        private readonly static Color Gold = new(2.1f, .68f, .08f);
        // Two limbs with four strokes each, shaft, three sparks, focus, flash and eye.
        private readonly LineRenderer[] _lines = new LineRenderer[17];
        private          Material       _material;
        private          Transform      _bow,          _nock, _drawingHand;
        private          Vector3        _restPosition, _restScale;
        private          Quaternion     _restRotation;
        private          bool           _pulled;
        private          ArcherRoll     _pose;
        private          Vector3        _direction;
        private          float          _rollStart = -1, _rollDuration;
        private          float          _drawStart = -1, _drawDuration, _release = -1;
        private          bool           _primed;
        private          CharacterCore  _target;
        private          float          _markUntil;
        private          int            _used;

        internal void Initialize(Animator animator, Transform bow)
        {
            _bow         = bow;
            _nock        = bow.Find("stringJoint");
            _drawingHand = animator.GetBoneTransform(HumanBodyBones.RightHand).Find("R_equip_joint");
            _pose        = new ArcherRoll(animator, bow);
        }

        internal void Play(VfxType type, Quaternion facing, float duration)
        {
            switch(type)
            {
                case VfxType.EvasiveRoll:
                    _rollStart    = Time.time;
                    _direction    = facing * Vector3.forward;
                    _rollDuration = Mathf.Max(.01f, duration);
                    _primed       = true;
                    _drawStart    = _release = -1;
                    break;
                case VfxType.BowCharge:
                    _drawStart    = Time.time;
                    _drawDuration = Mathf.Max(.01f, duration);
                    _release      = -1;
                    break;
                case VfxType.BowRelease:
                    _release   = Time.time;
                    _drawStart = -1;
                    _primed    = false;
                    break;
                case VfxType.BowCancel:
                    _drawStart = -1;
                    break;
            }
        }

        internal void Mark(CharacterCore target)
        {
            _target    = target;
            _markUntil = Time.time + 4f;
        }

        internal void Clear()
        {
            _pose?.Restore();
            RestoreString();
            _target    = null;
            _primed    = false;
            _rollStart = _drawStart = _release = -1;
            foreach(var line in _lines)
                if(line)
                    line.enabled = false;
        }

        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            if(_material) Destroy(_material);
        }

        private LineRenderer Stroke(int count, Color color, float width)
        {
            var line = _lines[_used];
            if(!line)
            {
                if(!_material)
                {
                    _material = new Material(Resources.Load<Shader>("CombatFeedback"));
                    _material.SetFloat("_Shape", 3);
                }
                line = new GameObject("Archer light").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial    = _material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows    = false;
                line.useWorldSpace     = true;
                _lines[_used]          = line;
            }
            _used++;
            line.enabled       = true;
            line.positionCount = count;
            line.startColor    = line.endColor = color;
            line.startWidth    = line.endWidth = width;
            return line;
        }

        private void Beam(Vector3 from, Vector3 to, Color tint, float width)
        {
            var line = Stroke(2, tint, width);
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        private void Ring(Vector3 center, Vector3 x, Vector3 y, float radius, float width, Color tint)
        {
            var ring = Stroke(33, tint, width);
            for(int i = 0; i <= 32; i++)
            {
                float a = i * Mathf.PI / 16;
                ring.SetPosition(i, center + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius);
            }
        }

        private void Wind(float t)
        {
            var right = Vector3.Cross(Vector3.up, _direction);
            for(int side = -1; side <= 1; side += 2)
            {
                var line = Stroke(16, side < 0 ? Jade : Gold, .066f * Mathf.Sin(t * Mathf.PI));
                line.startWidth = .002f;
                for(int i = 0; i < 16; i++)
                {
                    float f     = i / 15f;
                    float angle = (t * 2 + f * .87f) * Mathf.PI;
                    line.SetPosition(i, transform.position + right * (.51f * side)
                                                           + Vector3.up * (-.34f + .52f * Mathf.Cos(angle))
                                                           + _direction * (.62f * Mathf.Sin(angle) - (1 - f) * 1.15f));
                }
            }
        }

        private void RestoreString()
        {
            if(!_pulled) return;
            _nock.localPosition = _restPosition;
            _nock.localRotation = _restRotation;
            _nock.localScale    = _restScale;
            _pulled             = false;
        }

        private void DrawString(float weight)
        {
            // The imported arrow and the middle of the string are skinned to the same joint.
            _restPosition = _nock.localPosition;
            _restRotation = _nock.localRotation;
            _restScale    = _nock.localScale;
            _pulled       = true;
            var original = _nock.TransformVector(new Vector3(.14f, .07f, .77f));
            var tip      = _nock.position + original;
            _nock.position = Vector3.Lerp(_nock.position, _drawingHand.position, weight);
            var   aim     = tip - _nock.position;
            float stretch = Mathf.Clamp(aim.magnitude / original.magnitude, 1, 1.95f);
            _nock.localScale = Vector3.Scale(_restScale, new Vector3(1, 1, stretch));
            var shaft = _nock.TransformVector(new Vector3(.14f, .07f, .77f));
            _nock.rotation = Quaternion.FromToRotation(shaft, aim) * _nock.rotation;
        }

        private void Bow(float progress, float flash)
        {
            bool  drawing = progress >= 0;
            float p       = Mathf.Max(0, progress);
            if(drawing) DrawString(Mathf.SmoothStep(0, 1, p * _drawDuration / .37f));
            var center = _bow.position;
            var axis   = _bow.right;
            var limb   = _bow.forward;
            var side   = _bow.up;
            var color  = drawing ? Color.Lerp(Jade, Gold, p * p) : Gold;
            for(int sign = -1; sign <= 1; sign += 2)
            {
                var tip  = center + limb * (.86f * sign) - axis * .39f;
                var line = Stroke(4, color, .037f + p * .04f);
                line.SetPosition(0, tip);
                line.SetPosition(1, center + limb * (.43f * sign) - axis * .085f);
                line.SetPosition(2, center + limb * (.15f * sign));
                line.SetPosition(3, center);
                line.endWidth = .014f;
                if(!drawing) continue;
                float phase = Mathf.Repeat(p * 2.7f, 1);
                var   spark = Vector3.Lerp(tip, center, phase) + axis * (.12f * Mathf.Sin(phase * Mathf.PI));
                Beam(spark - side * .068f, spark + side * .068f, Color.white, .044f);
                Beam(tip, _nock.position, Jade, .015f + .011f * p);
            }
            if(drawing)
            {
                Beam(_nock.position, _nock.TransformPoint(new Vector3(.14f, .07f, .77f)), color, .047f);
                for(int j = 0; j < 3; j++)
                {
                    float a     = j * Mathf.PI * 2 / 3 + p * 6;
                    var   d     = limb * Mathf.Sin(a) + side * Mathf.Cos(a);
                    var   start = center + d * (.61f - .5f * p);
                    Beam(start, start - d * .106f + axis * .084f, color, .044f);
                }
                Ring(center, limb, side, .34f - .21f * p, .021f + .022f * p, color);
            }
            if(flash >= 0 && flash < 1)
            {
                Ring(center, limb, side, .16f + .54f * flash, .071f * (1 - flash), Gold);
                Beam(center - limb * .33f, center + limb * .33f, Color.white, .105f * (1 - flash));
            }
        }

        private void Eye()
        {
            if(!_target || Time.time >= _markUntil || _target.HealthController.IsDead ||
               _target.CombatSystem is Combat.AssassinCombat { Hidden: true })
            {
                _target = null;
                return;
            }
            var cam = Camera.main;
            if(!cam) return;
            var center = _target.transform.position + Vector3.up * 1.85f;
            var x      = cam.transform.right;
            var y      = cam.transform.up;
            var eye    = Stroke(5, Gold, .055f);
            eye.SetPosition(0, center - x * .32f);
            eye.SetPosition(1, center + y * .18f);
            eye.SetPosition(2, center + x * .32f);
            eye.SetPosition(3, center - y * .18f);
            eye.SetPosition(4, center - x * .32f);
            Ring(center, x, y, .071f, .05f, Jade);
        }

        private void Update()
        {
            _pose?.Restore();
            RestoreString();
        }

        private void LateUpdate()
        {
            int previous = _used;
            _used = 0;
            if(_rollStart >= 0)
            {
                float t = (Time.time - _rollStart) / _rollDuration;
                if(t < 1)
                {
                    _pose.Sample(t, _direction);
                    Wind(t);
                }
                else _rollStart = -1;
            }
            if(_drawStart >= 0 && Time.time - _drawStart > _drawDuration + 1f) _drawStart = -1;
            if(_release >= 0 && Time.time - _release > .18f) _release                     = -1;
            if(_rollStart < 0 && (_drawStart >= 0 || _release >= 0 || _primed))
            {
                float charge = _drawStart < 0 ? -1 : Mathf.Clamp01((Time.time - _drawStart) / _drawDuration);
                float flash = _release >= 0 ? (Time.time - _release) / .18f :
                    charge >= 1             ? (Time.time - _drawStart - _drawDuration) / .25f : -1f;
                Bow(charge, flash);
            }
            if(_target) Eye();
            for(int i = _used; i < previous; i++) _lines[i].enabled = false;
        }
    }
}
