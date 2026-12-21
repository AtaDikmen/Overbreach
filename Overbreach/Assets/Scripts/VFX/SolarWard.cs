using UnityEngine;

namespace VFX
{
    public sealed class SolarWard : MonoBehaviour
    {
        private  float _start;
        internal bool  Shield { get; set; }

        private void OnEnable()
        {
            _start = Time.time;
            Update();
        }

        private void Update()
        {
            // The pool attaches the root one metre above the entity centre.
            float age   = Time.time - _start;
            float pulse = Mathf.Sin(age * 4f);
            if(Shield)
            {
                var orbit = Quaternion.Euler(0, age * 115, 0);
                transform.localPosition = Vector3.down * (1 + .12f * pulse) + orbit * Vector3.forward * .82f;
                transform.localRotation = orbit * Quaternion.Euler(90, 0, 0);
                transform.localScale    = Vector3.one * (1.65f + .2f * pulse);
                return;
            }
            transform.localPosition = Vector3.down * (1.83f + .045f * pulse);
            transform.localRotation = Quaternion.Euler(0, age * 42, 0);
            float size = (3.5f + .2f * pulse) * Mathf.SmoothStep(.25f, 1, age * 4);
            transform.localScale = new Vector3(size, .2f, size);
        }
    }
}
