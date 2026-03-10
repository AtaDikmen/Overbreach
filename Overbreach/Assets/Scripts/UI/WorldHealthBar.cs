using Character;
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

        private Transform _mainCameraTransform;

        private void Awake()
        {
            if(Camera.main != null)
                _mainCameraTransform = Camera.main.transform;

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
                fillImage.fillAmount = fillAmount;
            }
        }

        private void LateUpdate()
        {
            transform.localPosition = offset;
            
            if(lookAtCamera && _mainCameraTransform != null)
                transform.LookAt(transform.position + _mainCameraTransform.forward);
        }
    }
}
