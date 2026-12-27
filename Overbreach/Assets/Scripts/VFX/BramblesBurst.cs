using UnityEngine;

namespace VFX
{
    public sealed class BramblesBurst : MonoBehaviour
    {
        [SerializeField] private Renderer boundary;
        [SerializeField] private Transform[] roots;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Radius = Shader.PropertyToID("_Radius");
        private MaterialPropertyBlock _block;
        private Color _color;
        private float _start;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _color = boundary.sharedMaterial.GetColor(Tint);
        }

        private void OnEnable()
        {
            _start = Time.time;
            Sample(0);
        }

        private void Update() => Sample(Time.time - _start);

        private void Sample(float age)
        {
            // The ground strike happens once. Only the snare stays with the victim.
            var tint = _color;
            tint.a *= Mathf.SmoothStep(1, 0, (age - .25f) / .52f);
            _block.SetColor(Tint, tint);
            _block.SetFloat(Radius, Mathf.Clamp01(age / .32f));
            boundary.SetPropertyBlock(_block);
            for(int i = 0; i < roots.Length; ++i)
            {
                float t = age - i * .065f;
                float rise = Mathf.SmoothStep(0, 1, t / .16f);
                float retreat = Mathf.SmoothStep(0, 1, (t - .36f) / .46f);
                float height = rise * (1 - retreat);
                var patch = roots[i];
                if(patch.gameObject.activeSelf != (height > 0)) patch.gameObject.SetActive(height > 0);
                if(height <= 0) continue;
                float spread = .84f + .16f * rise;
                patch.localScale = new Vector3(spread, height * (1 + .12f * Mathf.Sin(t * 16f)), spread);
                patch.localPosition = Vector3.up * (.05f - .42f * retreat);
            }
        }
    }
}
