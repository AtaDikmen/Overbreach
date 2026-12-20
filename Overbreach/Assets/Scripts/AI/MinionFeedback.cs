using Character;
using Enums;
using UnityEngine;
using UnityEngine.Rendering;

namespace AI
{
    // Lives on the pooled visual child on every client. Never moves the network root.
    public sealed class MinionFeedback : MonoBehaviour
    {
        private readonly static int                   BaseColor = Shader.PropertyToID("_BaseColor");
        private                 MaterialPropertyBlock _tint;
        private                 MinionSync            _sync;
        private                 MinionCombat          _combat;
        private                 HealthController      _health;
        private                 MinionVoiceController _voice;
        private                 Renderer[]            _renderers;
        private                 Vector3               _restScale;
        private                 float                 _previous, _maximum, _hitUntil;
        private                 bool                  _flashing;
        private                 LineRenderer          _line;
        private                 Material              _material, _dustMaterial;
        private                 ParticleSystem        _dust;
        private                 Vector3               _center;
        private                 Color                 _color;
        private                 float                 _start, _duration, _radius;
        private const           int                   Segments = 48;

        private void Awake()
        {
            _tint      = new MaterialPropertyBlock();
            _sync      = GetComponentInParent<MinionSync>(true);
            _combat    = _sync.GetComponent<MinionCombat>();
            _health    = _sync.GetComponent<HealthController>();
            _voice     = GetComponentInChildren<MinionVoiceController>(true);
            _restScale = transform.localScale;
            _renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(true),
                r => r is SkinnedMeshRenderer or MeshRenderer && r.sharedMaterial && r.sharedMaterial.HasProperty(BaseColor));
        }

        private void OnEnable()
        {
            _previousPosition = _sync.transform.position;
            _previous = _health.CurrentHealth;
            _maximum  = _health.MaxHealth;
            _health.OnHealthChanged.AddListener(HealthChanged);
            _sync.OnStateChanged += StateChanged;
            _sync.OnHealPulse    += HealPulse;
        }

        private void OnDisable()
        {
            if(_health) _health.OnHealthChanged.RemoveListener(HealthChanged);
            if(_sync)
            {
                _sync.OnStateChanged -= StateChanged;
                _sync.OnHealPulse    -= HealPulse;
            }
            Restore();
            Hide();
            if(_dust) _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDestroy()
        {
            if(_material) Destroy(_material);
            if(_dustMaterial) Destroy(_dustMaterial);
        }

        private void StateChanged(MinionStateEnum state)
        {
            if(state == MinionStateEnum.Dead)
            {
                Restore();
                Hide();
                _voice.PlayDeathSfx();
                if(_combat.Data.Type == MinionType.Golem)
                    Pulse(_sync.transform.position, 3.6f, 0.55f, new Color(1f, 0.59f, 0.22f));
            }
            else if(_combat.Data.Type == MinionType.Caraxes) Hide();
        }

        private void HealthChanged(float value, float max)
        {
            bool hit = _sync.IsActive && _maximum == max && value < _previous && value > 0;
            _previous = value;
            _maximum  = max;
            if(hit) Flash();
        }

        private void Flash()
        {
            _flashing = true;
            _hitUntil = Time.time + 0.105f;
            _tint.SetColor(BaseColor, new Color(2.7f, 1.35f, 0.92f, 1));
            foreach(var r in _renderers)
                if(r)
                    r.SetPropertyBlock(_tint);
        }

        private void Restore()
        {
            if(!_flashing) return;
            foreach(var r in _renderers)
                if(r)
                    r.SetPropertyBlock(null);
            transform.localScale = _restScale;
            _flashing            = false;
        }

        private Vector3 _previousPosition;

        private void LateUpdate()
        {
            if(_flashing)
            {
                float remain = (_hitUntil - Time.time) / 0.105f;
                if(remain <= 0) Restore();
                else
                {
                    float kick = Mathf.Sin(remain * Mathf.PI) * (_combat.Data.Type == MinionType.Golem ? 0.024f : 0.055f);
                    transform.localScale = Vector3.Scale(_restScale, new Vector3(1 + kick * 0.5f, 1 - kick, 1 + kick * 0.5f));
                }
            }
            if(_sync.IsActive && _sync.CurrentStateEnum != MinionStateEnum.Dead)
            {
                var center = _sync.transform.position + Vector3.up * 0.09f;
                if(_combat.Data.Type == MinionType.Assassin)
                {
                    // Derive the dash cue from replicated motion, including on remote clients.
                    var position = _sync.transform.position;
                    float distance = Vector3.Distance(position, _previousPosition);
                    if(_duration <= 0 && distance > 11f * Time.deltaTime && distance < 6f)
                        Pulse(_previousPosition, 1.05f, 0.28f, new Color(0.44f, 0.22f, 0.87f));
                    _previousPosition = position;
                }
                if(_combat.Data.Type == MinionType.Commander)
                    Draw(center, Vector3.forward, MinionTactics.CommandRadius, 360f, new Color(1f, 0.78f, 0.21f, 0.33f), 0.06f);
                if(_combat.Data.Type == MinionType.Berserker)
                {
                    if(_health.CurrentHealth < _health.MaxHealth * MinionTactics.RageThreshold)
                        Draw(center, Vector3.forward, 0.85f, 360f, new Color(1f, 0.1f, 0.04f), 0.15f + 0.04f * Mathf.Sin(Time.time * 9f));
                    else Hide();
                }
            }
            if(_duration <= 0) return;
            float t = Mathf.Clamp01((Time.time - _start) / _duration);
            if(t >= 1)
            {
                Hide();
                return;
            }
            float radius = _radius * (1 - (1 - t) * (1 - t));
            var   color  = _color;
            color.a = 0.88f * (1 - t * t);
            Draw(_center, Vector3.forward, radius, 360f, color, 0.18f * (1 - 0.55f * t));
        }

        private void HealPulse()
        {
            if(!_sync.IsActive || _sync.CurrentStateEnum == MinionStateEnum.Dead) return;
            _voice.PlayAttackSfx();
            Pulse(_sync.transform.position, _combat.Data.HealRadius, 0.68f, new Color(0.24f, 1f, 0.63f));
        }

        public void Step(Vector3 contact) => Pulse(contact, 1.12f, 0.32f, new Color(0.86f, 0.65f, 0.42f));

        public void Slam(Vector3 point) => Pulse(point, 2.25f, 0.42f, new Color(1f, 0.62f, 0.24f));

        private void Pulse(Vector3 point, float radius, float duration, Color color)
        {
            _center   = point;
            _center.y = _sync.transform.position.y + 0.09f;
            if(_combat.Data.Type == MinionType.Golem) KickDust(radius);
            _start    = Time.time;
            _duration = duration;
            _radius   = radius;
            _color    = color;
        }

        private void KickDust(float radius)
        {
            if(!_dust)
            {
                var go = new GameObject("Golem dust");
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                _dust = go.AddComponent<ParticleSystem>();
                var main = _dust.main;
                main.playOnAwake     = false;
                main.loop            = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode     = ParticleSystemScalingMode.Shape;
                main.maxParticles    = 48;
                var emission = _dust.emission;
                emission.enabled = false;
                var shape = _dust.shape;
                shape.enabled = false;
                var fade = _dust.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0.6f, 0), new GradientAlphaKey(0, 1) });
                fade.color    = gradient;
                _dustMaterial = new Material(Resources.Load<Shader>("MinionPulse"));
                _dustMaterial.SetFloat("_Dust", 1);
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _dustMaterial;
                go.SetActive(true);
            }
            int count = Mathf.CeilToInt(radius * 6);
            for(int i = 0; i < count; i++)
            {
                var direction = Quaternion.AngleAxis(i * 137.5f, Vector3.up) * Vector3.forward;
                _dust.Emit(new ParticleSystem.EmitParams
                           {
                               position      = _center + direction * 0.12f,
                               velocity      = direction * (radius * (0.8f + 0.2f * (i % 4))) + Vector3.up * (0.3f + 0.22f * (i % 3)),
                               startSize     = radius * (0.24f + 0.08f * (i % 4)),
                               startLifetime = 0.32f + 0.08f * (i % 4),
                               startColor    = new Color(0.75f, 0.59f, 0.42f, 0.65f)
                           }, 1);
            }
        }

        public void Warn(float progress)
        {
            var mouth = _combat.BreathOrigin;
            if(!mouth) return;
            var origin = mouth.position;
            origin.y = _sync.transform.position.y + 0.09f;
            var forward                              = Vector3.ProjectOnPlane(mouth.forward, Vector3.up).normalized;
            if(forward.sqrMagnitude < 0.01f) forward = _sync.transform.forward;
            Draw(origin, forward, _combat.Data.AttackRange, _combat.Data.AoeConeAngle,
                Color.Lerp(new Color(1f, 0.22f, 0.035f, 0.45f), new Color(1f, 0.65f, 0.08f, 1f), progress),
                0.12f + 0.12f * progress);
        }

        public void Hide()
        {
            _duration = 0;
            if(_line) _line.enabled = false;
        }

        private void Draw(Vector3 center, Vector3 forward, float radius, float angle, Color color, float width)
        {
            if(!_line)
            {
                var go = new GameObject("Minion ground cue");
                go.transform.SetParent(transform, false);
                _line                   = go.AddComponent<LineRenderer>();
                _material               = new Material(Resources.Load<Shader>("MinionPulse"));
                _line.sharedMaterial    = _material;
                _line.shadowCastingMode = ShadowCastingMode.Off;
                _line.receiveShadows    = false;
                _line.useWorldSpace     = true;
                _line.loop              = true;
                _line.numCornerVertices = 2;
            }
            _line.enabled         = true;
            _line.startColor      = _line.endColor = color;
            _line.widthMultiplier = width;
            bool sector = angle < 360f;
            _line.positionCount = sector ? Segments + 2 : Segments;
            if(sector) _line.SetPosition(0, center);
            var step   = Quaternion.AngleAxis(angle / Segments, Vector3.up);
            var offset = Quaternion.AngleAxis(-angle * 0.5f, Vector3.up) * forward * radius;
            for(int i = sector ? 1 : 0; i < _line.positionCount; i++)
            {
                _line.SetPosition(i, center + offset);
                offset = step * offset;
            }
        }
    }
}
