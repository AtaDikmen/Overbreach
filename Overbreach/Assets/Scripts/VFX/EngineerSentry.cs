using UnityEngine;

namespace VFX
{
    public sealed class EngineerSentry : MonoBehaviour
    {
        [SerializeField] private Transform   swivel;
        [SerializeField] private Transform[] barrels;
        [SerializeField] private Transform[] muzzles;
        private readonly         float[]     _kick = new float[2];
        private                  Vector3     _rest;
        private                  int         _primary;
        internal                 int         Owner { get; set; }

        private void Awake() => _rest = barrels[0].localPosition;

        private void OnEnable()
        {
            swivel.localRotation = Quaternion.identity;
            _primary             = 1;
            for(int i = 0; i < barrels.Length; i++)
            {
                _kick[i]                 = 0;
                barrels[i].localPosition = _rest;
                muzzles[i].gameObject.SetActive(false);
            }
        }

        internal Vector3 Fire(Vector3 target, bool fork)
        {
            if(!fork)
            {
                var direction                                      = Vector3.ProjectOnPlane(target - swivel.position, Vector3.up);
                if(direction.sqrMagnitude > .001f) swivel.rotation = Quaternion.LookRotation(direction);
                _primary = 1 - _primary;
            }
            int index = fork ? 1 - _primary : _primary;
            _kick[index]                 = .16f;
            barrels[index].localPosition = _rest;
            muzzles[index].gameObject.SetActive(true);
            return muzzles[index].position;
        }

        private void Update()
        {
            for(int i = 0; i < barrels.Length; i++)
            {
                if(_kick[i] <= 0) continue;
                _kick[i]                 = Mathf.Max(0, _kick[i] - Time.deltaTime);
                barrels[i].localPosition = _rest - Vector3.forward * (.07f * Mathf.Sin(Mathf.PI * _kick[i] / .16f));
                if(_kick[i] < .09f) muzzles[i].gameObject.SetActive(false);
            }
        }
    }
}
