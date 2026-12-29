using UnityEngine;

namespace UI
{
    [RequireComponent(typeof(Camera))]
    public sealed class GateApproach : MonoBehaviour
    {
        private Camera  _camera;
        private Vector3 _destination;
        private float   _fieldOfView;
        private float   _elapsed;
        private float   _aspect;

        private void Awake()
        {
            _camera      = GetComponent<Camera>();
            _destination = transform.position;
            _fieldOfView = _camera.fieldOfView;
        }

        private void Update()
        {
            if(!Mathf.Approximately(_aspect, _camera.aspect))
            {
                _aspect = _camera.aspect;
                // Match the login board's fit on narrower displays.
                float fit = Mathf.Max(1, (16f / 9) / _aspect);
                _camera.fieldOfView = 2 * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(_fieldOfView * Mathf.Deg2Rad * .5f) * fit);
            }

            if(_elapsed >= 4) return;
            _elapsed += Time.unscaledDeltaTime;
            float remaining = 1 - Mathf.SmoothStep(0, 1, _elapsed / 4);
            transform.position = _destination - (transform.forward * 3 + transform.right * .65f) * remaining;
        }
    }
}
