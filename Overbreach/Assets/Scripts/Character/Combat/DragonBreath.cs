using System.Collections.Generic;
using Classes;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    internal sealed class DragonBreath
    {
        private const    double                                                     Duration = 2.5, Interval = 0.25;
        private const    float                                                      Range    = 12f;
        private readonly Dictionary<int, (HealthController target, double lastHit)> _burns   = new();
        private readonly List<int>                                                  _expired = new();
        private          double                                                     _next;
        private          float                                                      _power;
        private          Animator                                                   _body;
        private          Transform                                                  _jaw, _snout;
        private          ParticleSystem                                             _fire;
        private readonly ParticleSystem.Particle[]                                  _particles = new ParticleSystem.Particle[96];
        private          Material                                                   _material;
        private          AudioSource                                                _sound;
        public           bool                                                       Active { get; private set; }

        public void Start(CharacterCore hero, float power)
        {
            _next                        = hero.RealtimeView.realtime.room.time;
            _power                       = power;
            hero.Sync.State.breathVector = hero.transform.forward * Range;
            hero.Sync.State.breathEnd    = _next + Duration;
            hero.StatsController.AddModifier(StatType.MoveSpeed,
                new StatModifier(0.6f, StatModType.PercentMult, 300, this));
            Active = true;
        }

        public void Stop(CharacterCore hero)
        {
            if(!Active) return;
            Active = false;
            hero.StatsController.RemoveAllModifiersFromSource(StatType.MoveSpeed, this);
            if(hero.Sync && hero.Sync.State != null) hero.Sync.State.breathEnd = 0;
            Hide();
        }

        public bool Animate(CharacterCore hero, Animator body)
        {
            var end = hero.Sync.State.breathEnd;
            if(end <= 0 && !_fire) return false;
            double remaining = end - hero.RealtimeView.realtime.room.time;
            if(remaining <= 0 || hero.HealthController.IsDead ||
               (Active && !hero.IsBot && !hero.StateMachine.InputEnabled))
            {
                Stop(hero);
                Hide();
                return false;
            }
            if(!_fire)
            {
                _body = body;
                foreach(var bone in body.GetComponentsInChildren<Transform>())
                {
                    if(bone.name == "Jaw3") _jaw         = bone;
                    if(bone.name == "UpperHead2") _snout = bone;
                }
                // Stretch the open-jaw sweep (0.65 to 2.05 seconds) over the channel.
                float elapsed = (float)(Duration - remaining);
                body.speed = 0.56f;
                body.CrossFadeInFixedTime("Flame Attack", 0.07f, 0, 0.65f + elapsed * body.speed);
                CreateFire(hero, elapsed);
            }
            return true;
        }

        public void Tick(CharacterCore hero, bool firstForm)
        {
            if(!firstForm && _fire) Hide();
            if(!_fire && _burns.Count == 0) return;
            double now    = hero.RealtimeView.realtime.room.time;
            var    state  = hero.Sync.State;
            var    mouth  = _jaw && _snout ? (_jaw.position + _snout.position) * 0.5f : hero.transform.position;
            var    vector = state.breathVector;
            if(Active && _fire)
            {
                var camera = hero.MainCameraTransform;
                var ray = hero.IsBot ? new Ray(mouth, hero.BotAimPoint - mouth) :
                    camera           ? new Ray(camera.position, camera.forward) : new Ray(mouth, hero.transform.forward);
                var shot = ProjectileAim.Solve(ray, hero.transform.position, mouth, hero.transform, hero.PlayerTeam, Range, 0.04f);
                // A jaw poking through cover must not start the beam behind the wall.
                vector = shot.Origin == mouth ? shot.End - mouth : Vector3.zero;
                if((vector - state.breathVector).sqrMagnitude > 0.001f) state.breathVector = vector;
            }
            if(_fire) Draw(mouth, vector);
            if(!hero.RealtimeView.isOwnedLocallySelf) return;
            while(_next <= now && (Active || _burns.Count > 0))
            {
                if(Active && _next < state.breathEnd && vector.sqrMagnitude > 0.001f)
                    Scorch(hero, mouth, vector);
                Burn(hero);
                _next += Interval;
            }
        }

        private void Scorch(CharacterCore hero, Vector3 mouth, Vector3 vector)
        {
            float length = vector.magnitude;
            var   axis   = vector / length;
            foreach(var enemy in hero.Nearby(mouth, length + 0.5f, false, true))
            {
                var   delta = enemy.transform.position - mouth;
                float depth = Vector3.Dot(delta, axis);
                if(depth < -0.45f || depth > length || (delta - axis * depth).magnitude > 0.65f + depth * 0.16f ||
                   ProjectileAim.WorldHit(new Ray(mouth, delta), delta.magnitude, 0.03f,
                       hero.transform, hero.PlayerTeam, out _)) continue;
                _burns[enemy.EntityID] = (enemy, _next);
                hero.Apply(enemy, DamageType.Burn, _power * 0.2f);
            }
        }

        private void Burn(CharacterCore hero)
        {
            _expired.Clear();
            foreach(var pair in _burns)
            {
                var (target, last) = pair.Value;
                int ticks = Mathf.RoundToInt((float)((_next - last) / Interval));
                if(!target || !target.isActiveAndEnabled || target.EntityID != pair.Key || target.IsDead || ticks > 8)
                    _expired.Add(pair.Key);
                else if(ticks > 0 && ticks % 2 == 0)
                    hero.Apply(target, DamageType.Burn, _power * 0.075f);
            }
            foreach(int id in _expired) _burns.Remove(id);
        }

        private void CreateFire(CharacterCore hero, float elapsed)
        {
            var root = new GameObject("Dragon's Breath");
            root.transform.position = hero.transform.position;
            _sound                  = root.AddComponent<AudioSource>();
            hero.AudioPool.PlayOnSource(_sound, SoundType.Sfx_CaraxesBreath, elapsed);
            _sound.loop = true;
            _fire       = root.AddComponent<ParticleSystem>();
            _fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var emission = _fire.emission;
            emission.enabled = false;
            var shape = _fire.shape;
            shape.enabled = false;
            var main = _fire.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSpeed      = 0;
            main.maxParticles    = _particles.Length;
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sortMode       = ParticleSystemSortMode.Distance;
            _material               = new Material(Resources.Load<Shader>("DragonBreath"));
            renderer.sharedMaterial = _material;
            _fire.Play();
        }

        // Rebuild the stream in mouth space so quick turns never leave damaging-looking trails.
        private void Draw(Vector3 mouth, Vector3 vector)
        {
            float length = vector.magnitude;
            if(length < 0.05f)
            {
                _fire.Clear();
                return;
            }
            _fire.transform.SetPositionAndRotation(mouth, Quaternion.LookRotation(vector));
            int count = Mathf.Min(_particles.Length / 2, Mathf.CeilToInt(length * 4));
            for(int i = 0; i < count; i++)
            {
                float z      = (i + Mathf.Repeat(Time.time * 14, 1)) * length / count;
                float radius = 0.21f + 0.16f * z;
                float phase  = z * 2 - Time.time * 11;
                var puff = new ParticleSystem.Particle
                           {
                               startLifetime = 1, remainingLifetime = 1,
                               position      = new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * 1.3f), 0) * (radius * 0.22f) + Vector3.forward * z,
                               startSize     = 2.25f * radius,
                               rotation      = phase * 57.3f,
                               startColor    = new Color(1, 1 - z / Range, 0, Mathf.Clamp01((length - z) / radius))
                           };
                _particles[i * 2]     =  puff;
                puff.position         += new Vector3(Mathf.Sin(i * 37), Mathf.Cos(i * 29), 0) * radius;
                puff.startSize        =  0.045f + 0.05f * Mathf.Sin(phase) * Mathf.Sin(phase);
                puff.startColor       =  Color.yellow;
                _particles[i * 2 + 1] =  puff;
            }
            _fire.SetParticles(_particles, count * 2);
        }

        private void Hide()
        {
            if(!_body && !_fire) return;
            if(_body) _body.speed = 1;
            _body = null;
            if(_sound) _sound.Stop();
            if(_fire) Object.Destroy(_fire.gameObject);
            if(_material) Object.Destroy(_material);
            _fire = null;
        }

        public void Clear(CharacterCore hero)
        {
            Stop(hero);
            Hide();
            _burns.Clear();
        }
    }
}
