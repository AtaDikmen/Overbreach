using PrimeTween;
using UnityEngine;

namespace AI
{
    public class HealerHoverVisuals : MonoBehaviour
    {
        [Header("Hover Settings")]
        [SerializeField] private float flightHeight = 2.5f;  // Yerden yükseklik
        [SerializeField] private float hoverDistance = 0.5f; // Süzülme esnekliği
        [SerializeField] private float hoverDuration = 1.5f; // Yukarı/aşağı hareket hızı

        private void Start()
        {
            // Modeli direkt yukarı kaldır
            transform.localPosition = new Vector3(transform.localPosition.x, flightHeight, transform.localPosition.z);

            // Sonsuz bir şekilde yukarı-aşağı süzül (GC üretmeyen PrimeTween yoyo animasyonu)
            Tween.LocalPositionY(transform, endValue: flightHeight + hoverDistance, duration: hoverDuration, ease: Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);
        }

        private void OnDisable()
        {
            Tween.StopAll(transform);
        }
    }
}
