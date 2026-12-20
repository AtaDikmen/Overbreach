using UnityEngine;

namespace UI
{
    public sealed class GateApproach : MonoBehaviour
    {
        private Vector3 _destination;
        private float _elapsed;

        private void OnEnable()
        {
            _destination = transform.position;
            _elapsed = 0;
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, _elapsed / 4);
            transform.position = _destination - transform.forward * (4 * (1 - t));
            if (t >= 1) enabled = false;
        }
    }
}
