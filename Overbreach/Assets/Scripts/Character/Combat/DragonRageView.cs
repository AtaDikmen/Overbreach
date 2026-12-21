using UnityEngine;
using UnityEngine.Rendering;

namespace Character.Combat
{
    // The plate mesh uses the same bone order on both the menu and gameplay rigs.
    internal sealed class DragonRageView
    {
        private static readonly int Heat = Shader.PropertyToID("_Heat");
        private readonly MaterialPropertyBlock _properties = new();
        private readonly SkinnedMeshRenderer _plate;
        private readonly Transform _sword;
        private Material _fire;
        private ParticleSystem[] _effects;
        private int _stage;

        public DragonRageView(SkinnedMeshRenderer plate, Transform sword)
        {
            _plate = plate;
            _sword = sword;
        }

        public void Show(int stage)
        {
            if(!_plate || _stage == stage) return;
            _stage = stage;
            _plate.GetPropertyBlock(_properties);
            _properties.SetFloat(Heat, stage);
            _plate.SetPropertyBlock(_properties);

            if(stage == 2 && _effects == null)
            {
                _fire = new Material(Resources.Load<Shader>("DragonBreath"));
                var bones = _plate.bones;
                _effects = new[] { Create(bones[1], false), Create(bones[2], false), Create(_sword, true) };
            }
            if(_effects == null) return;
            foreach(var fx in _effects)
            {
                if(stage == 2) fx.Play();
                else fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private ParticleSystem Create(Transform parent, bool blade)
        {
            var root = new GameObject(blade ? "Blazing greatsword" : "Shoulder embers");
            root.layer = _plate.gameObject.layer;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = blade ? Vector3.left * 0.93f : Vector3.up * 0.21f;
            var fx = root.AddComponent<ParticleSystem>();
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fx.main;
            main.playOnAwake = false;
            main.simulationSpace = blade ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startLifetime = blade ? new ParticleSystem.MinMaxCurve(0.13f, 0.26f) : new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            main.startSpeed = 0;
            main.startSize = blade ? new ParticleSystem.MinMaxCurve(0.14f, 0.26f) : new ParticleSystem.MinMaxCurve(0.035f, 0.072f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.red, Color.yellow);
            main.maxParticles = blade ? 96 : 24;
            var velocity = fx.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = blade ? 0.68f : 0.88f;
            var shape = fx.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = blade ? new Vector3(1.36f, 0.055f, 0.055f) : new Vector3(0.17f, 0.14f, 0.24f);
            var emission = fx.emission;
            emission.rateOverTime = blade ? 340 : 21;
            var size = fx.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = fx.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = _fire;
            return fx;
        }

        public void Dispose()
        {
            if(_effects != null)
                foreach(var fx in _effects)
                    if(fx) Object.Destroy(fx.gameObject);
            if(_fire) Object.Destroy(_fire);
        }
    }
}
