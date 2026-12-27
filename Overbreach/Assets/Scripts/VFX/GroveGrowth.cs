using UnityEngine;

namespace VFX
{
    // Each child is a single batch of plants, ordered from the centre outwards.
    public sealed class GroveGrowth : MonoBehaviour
    {
        private float _start;

        private void OnEnable()
        {
            _start = Time.time;
            Grow(0);
        }

        private void Update() => Grow(Time.time - _start);

        private void Grow(float age)
        {
            float fade = Mathf.SmoothStep(1, 0, (age - 5.4f) / .6f);
            for(int i = 0; i < transform.childCount; i++)
            {
                float height = Mathf.SmoothStep(0, 1, (age - .14f * i) / .52f) * fade;
                var patch = transform.GetChild(i);
                if(patch.gameObject.activeSelf != (height > 0)) patch.gameObject.SetActive(height > 0);
                if(height > 0 && patch.localScale.y != height) patch.localScale = new Vector3(1, height, 1);
            }
        }
    }
}
