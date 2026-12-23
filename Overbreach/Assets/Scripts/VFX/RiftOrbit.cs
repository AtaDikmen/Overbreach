using UnityEngine;

namespace VFX
{
    public sealed class RiftOrbit : MonoBehaviour
    {
        [SerializeField] private float      degreesPerSecond = 24f;
        [SerializeField] private float      lift;
        private                  Vector3    _origin;
        private                  Quaternion _rest;

        private void Awake()
        {
            _origin = transform.localPosition;
            _rest   = transform.localRotation;
        }

        private void Update() => Animate(Time.time);

        private void Animate(float time)
        {
            transform.localRotation = _rest * Quaternion.AngleAxis(time * degreesPerSecond, Vector3.forward);
            if(lift > 0) transform.localPosition = _origin + _rest * Vector3.up * (lift * Mathf.Sin(time * 2f));
        }
    }
}
