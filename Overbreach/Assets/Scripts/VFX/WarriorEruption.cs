using UnityEngine;

namespace VFX
{
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class WarriorEruption : MonoBehaviour
    {
        private readonly static int                   Age = Shader.PropertyToID("_Age");
        private                 MaterialPropertyBlock _properties;
        private                 MeshRenderer          _spikes;
        private                 float                 _start;

        private void OnEnable()
        {
            _spikes         =   GetComponent<MeshRenderer>();
            _properties     ??= new MaterialPropertyBlock();
            _start          =   Time.time;
            _spikes.enabled =   true;
            Update();
        }

        private void Update()
        {
            if(!_spikes.enabled) return;
            float age = Time.time - _start;
            _properties.SetFloat(Age, age);
            _spikes.SetPropertyBlock(_properties);
            if(age >= 1f) _spikes.enabled = false;
        }
    }
}
