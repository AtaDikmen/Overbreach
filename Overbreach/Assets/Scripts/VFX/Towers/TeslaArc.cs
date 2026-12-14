using UnityEngine;

namespace VFX
{
    public sealed class TeslaArc : MonoBehaviour
    {
        [SerializeField] private LineRenderer core;
        [SerializeField] private LineRenderer glow;
        [SerializeField] private LineRenderer fork;
        private readonly         Vector3[]    _points = new Vector3[15];
        private readonly         Vector3[]    _branch = new Vector3[5];
        private                  Vector3      _end;
        private                  float        _startTime, _duration, _strength;
        private                  int          _frame;

        public void Configure(Vector3 end, int bounce, float duration)
        {
            _end       = end;
            _strength  = Mathf.Pow(0.8f, bounce);
            _duration  = Mathf.Max(duration, 0.01f);
            _startTime = Time.time;
            _frame     = -1;
            Update();
        }

        private void Update()
        {
            float progress = Mathf.Clamp01((Time.time - _startTime) / _duration);
            float width    = _strength * (1 - progress * progress);
            core.widthMultiplier = 0.068f * width;
            glow.widthMultiplier = 0.23f * width;
            fork.widthMultiplier = 0.035f * width;
            int frame = (int)(progress * 4);
            if(frame == _frame) return;
            _frame = frame;

            Vector3 axis         = _end.normalized;
            Vector3 side         = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 up           = Vector3.Cross(axis, side);
            float   displacement = Mathf.Min(0.36f, _end.magnitude * 0.075f);
            for(int i = 0; i < _points.Length; i++)
            {
                float t      = i / (float)(_points.Length - 1);
                float phase  = i * 2.37f + frame * 4.73f;
                var   offset = side * Mathf.Sin(phase) + up * Mathf.Cos(phase * 1.7f);
                _points[i] = _end * t + offset * (displacement * Mathf.Sin(Mathf.PI * t));
            }
            _branch[0] = _points[5];
            for(int i = 1; i < _branch.Length; i++)
                _branch[i] = _points[5 + i] + side * (displacement * i * 0.62f);
            core.SetPositions(_points);
            glow.SetPositions(_points);
            fork.SetPositions(_branch);
        }
    }
}
