using UnityEngine;

namespace AI.Navigation
{
    public enum RecoveryStep { None, Repath, Sidestep, Abandon }

    public sealed class PathProgress
    {
        private float        _since;
        private Vector3      _origin;
        private float        _distanceAtDetour;
        private int          _target;
        private RecoveryStep _step;

        public void Reset(Vector3 position, float now, int target)
        {
            _origin = position;
            _since  = now;
            _target = target;
            _step   = RecoveryStep.None;
        }

        internal RecoveryStep BeginSidestep(float distance)
        {
            _distanceAtDetour = distance;
            return _step = RecoveryStep.Sidestep;
        }

        public RecoveryStep Check(Vector3 position, float now, int target, bool shouldMove, float distance)
        {
            // A lateral detour alone is not progress towards the original goal.
            bool advanced = _step == RecoveryStep.Sidestep
                ? distance < _distanceAtDetour - 0.35f
                : (position - _origin).sqrMagnitude >= 0.25f;
            if(!shouldMove || target != _target || advanced)
            {
                Reset(position, now, target);
                return RecoveryStep.None;
            }

            float elapsed = now - _since;
            if(elapsed >= 4.5f)
            {
                Reset(position, now, target);
                return RecoveryStep.Abandon;
            }
            if(elapsed >= 3f && _step != RecoveryStep.Sidestep)
                return BeginSidestep(distance);
            if(elapsed >= 1.5f && _step == RecoveryStep.None) return _step = RecoveryStep.Repath;
            return RecoveryStep.None;
        }
    }
}
