using Models;
using Normal.Realtime;
using UnityEngine;

namespace Character.Animation
{
    public class ArcherSpineCorrection : RealtimeComponent<ArcherSpineModel>
    {
        [Header("Bone References")]
        [SerializeField] private Transform chestBone;

        [Header("Correction Settings")]
        [SerializeField] private Vector3 correctionOffset = new Vector3(40, 0, 0);

        [SerializeField] private float lerpSpeed = 5f;

        private float _currentWeight = 0f;

        public void SetAiming(bool isAiming)
        {
            if(model != null && realtimeView.isOwnedLocallySelf)
                model.isAiming = isAiming;
        }

        private void LateUpdate()
        {
            if(chestBone == null) return;

            bool isAiming = model is { isAiming: true };

            float targetWeight = isAiming ? 1f : 0f;

            _currentWeight = Mathf.Lerp(_currentWeight, targetWeight, Time.deltaTime * lerpSpeed);

            if(_currentWeight > 0.01f)
                chestBone.localEulerAngles += correctionOffset * _currentWeight;
        }
    }
}
