using Character;
using Enums;
using UnityEngine;

namespace VFX
{
    // Keep the imported Teleport prefab intact. Only its recall instance gets the vortex.
    internal sealed class RecallVortex
    {
        private readonly GameObject     _root;
        private readonly AudioSource    _charge;
        private readonly ParticleSystem _sparks;
        private readonly Transform      _circles;
        private readonly Transform      _glow;
        private          int            _emitted;

        public RecallVortex(CharacterCore hero, RecallSettings settings, float elapsed)
        {
            _root = Object.Instantiate(settings.effect, hero.transform, false);
            float progress = Mathf.Clamp01(elapsed / settings.duration);
            if(hero.AudioPool)
            {
                _charge              = _root.AddComponent<AudioSource>();
                _charge.dopplerLevel = 0;
                const float chargeSeconds = 4f;
                hero.AudioPool.PlayOnSource(_charge, SoundType.Sfx_RecallCharge, progress * chargeSeconds);
                _charge.pitch = chargeSeconds / settings.duration;
            }

            if(!settings.intensified) return;
            _sparks  = _root.GetComponent<ParticleSystem>();
            _circles = _root.transform.Find("Circles");
            _glow    = _root.transform.Find("Glow");
            _emitted = SparkCount(progress);
            if(!_sparks) return;
            var main = _sparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            if(elapsed > 0.05f)
            {
                _sparks.Simulate(elapsed, true, true, false);
                _sparks.Play(true);
            }
        }

        // The derivative of this curve controls emission. All clients spiral at the same rate.
        private static int SparkCount(float t) => Mathf.FloorToInt(64 * t + 180 * t * t * t);

        public void Sample(float t)
        {
            if(!_sparks) return;
            float power    = t * t;
            float collapse = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.87f, 1, t));
            float radius   = (1.25f + 0.28f * power) * (1 - 0.86f * collapse);
            if(_circles)
            {
                _circles.localScale    = Vector3.one * radius;
                _circles.localRotation = Quaternion.Euler(0, 180 * t + 540 * power, 0);
            }
            if(_glow) _glow.localScale = Vector3.one * (1 + 0.4f * power + 0.8f * collapse);

            int target = SparkCount(t);
            _emitted = Mathf.Max(_emitted, target - 24);
            while(_emitted < target)
            {
                int   i      = _emitted++;
                float angle  = i * 2.39996f;
                var   radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float life   = Mathf.Lerp(0.65f, 0.22f, power);
                var   start  = radial * radius + Vector3.up * (-0.9f + (i % 9) * 0.16f);
                var   end    = Vector3.up * (0.6f + power * 0.95f) + Vector3.Cross(Vector3.up, radial) * 0.32f;
                _sparks.Emit(new ParticleSystem.EmitParams
                             {
                                 position      = start,
                                 velocity      = (end - start) / life,
                                 startLifetime = life,
                                 startSize     = 0.036f + power * 0.038f,
                                 startColor    = Color.Lerp(new Color(0.23f, 0.5f, 1f), new Color(0.64f, 0.94f, 1f), power)
                             }, 1);
            }
        }

        public void Stop()
        {
            if(_charge) _charge.Stop();
            if(_root) Object.Destroy(_root);
        }
    }
}
