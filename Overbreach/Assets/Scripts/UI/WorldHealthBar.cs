using Character;
using Enums;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class WorldHealthBar : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private HealthController healthController;
        [SerializeField] private Image fillImage;

        [Header("Settings")]
        [SerializeField] private bool lookAtCamera = true;
        [SerializeField] private Vector3 offset = new Vector3(0, 2f, 0); // Karakterin/Kulenin ne kadar tepesinde duracak?

        private Camera _camera;
        [Header("Tower display")]
        [SerializeField] private Image _badge;
        [SerializeField] private Text _level;

        public void SetTower(Team team, int level)
        {
            if(fillImage == null || _badge == null || _level == null) return;
            _badge.color = fillImage.color = team switch
                                             {
                                                 Team.Blue => new Color32(52, 174, 255, 255),
                                                 Team.Red  => new Color32(255, 79, 76, 255),
                                                 _         => new Color32(180, 185, 196, 255)
                                             };
            _level.text = level.ToString();
        }

        private void Awake()
        {
            _camera = Camera.main;

            if(healthController == null)
                healthController = GetComponentInParent<HealthController>();
        }

        private void OnEnable()
        {
            if(healthController != null)
            {
                healthController.OnHealthChanged.AddListener(UpdateHealth);
                UpdateHealth(healthController.CurrentHealth, healthController.MaxHealth);
            }
        }

        private void OnDisable()
        {
            if(healthController != null)
                healthController.OnHealthChanged.RemoveListener(UpdateHealth);
        }

        private void UpdateHealth(float currentHealth, float maxHealth)
        {
            if(fillImage != null && maxHealth > 0)
            {
                float fillAmount = Mathf.Clamp01(currentHealth / maxHealth);
                if(_badge != null) fillImage.rectTransform.localScale = new Vector3(fillAmount, 1, 1);
                else fillImage.fillAmount                             = fillAmount;
            }
        }

        private void LateUpdate()
        {
            transform.localPosition = offset;

            if(!lookAtCamera) return;
            if(_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if(_camera == null) return;
            transform.rotation = _camera.transform.rotation;
            if(_badge == null) return;

            // Keep the badge readable at distance without growing indefinitely.
            float depth = Vector3.Dot(transform.position - _camera.transform.position, _camera.transform.forward);
            float viewHeight = _camera.orthographic ? 2f * _camera.orthographicSize :
                2f * depth * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            transform.localScale = Vector3.one * Mathf.Clamp(viewHeight * 0.032f, 1f, 3f);
        }
    }
}
