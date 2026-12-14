using AI;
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

        private Camera     _camera;
        private MinionSync _minion;
        private Image      _trailingFill;
        private Text       _delta;
        private float      _lastHealth, _lastMax, _trailStart, _deltaStart, _amount;

        private void CreateMinionOverlay()
        {
            _trailingFill      = Instantiate(fillImage, fillImage.transform.parent);
            _trailingFill.name = "Recent damage";
            _trailingFill.transform.SetSiblingIndex(fillImage.transform.GetSiblingIndex());
            _trailingFill.color         = new Color(1f, 0.69f, 0.26f, 0.94f);
            _trailingFill.raycastTarget = false;

            var label = new GameObject("Health change", typeof(RectTransform), typeof(Text), typeof(Outline));
            label.transform.SetParent(transform, false);
            _delta                          = label.GetComponent<Text>();
            _delta.font                     = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _delta.fontSize                 = 36;
            _delta.fontStyle                = FontStyle.Bold;
            _delta.alignment                = TextAnchor.MiddleCenter;
            _delta.raycastTarget            = false;
            _delta.rectTransform.sizeDelta  = new Vector2(200, 56);
            _delta.rectTransform.localScale = Vector3.one * (0.045f / Mathf.Max(0.5f, transform.parent.lossyScale.x));
            var outline = label.GetComponent<Outline>();
            outline.effectColor    = new Color(0.06f, 0.04f, 0.06f, 0.9f);
            outline.effectDistance = new Vector2(1.6f, -1.6f);
            _delta.enabled         = false;
        }

        private void ShowChange(float difference)
        {
            if(_camera == null || (_camera.transform.position - transform.position).sqrMagnitude > 1600f) return;
            bool combine = _delta.enabled && Time.time - _deltaStart < 0.22f && _amount * difference > 0;
            _amount        = combine ? _amount + difference : difference;
            _deltaStart    = Time.time;
            _delta.text    = (_amount > 0 ? "+" : "−") + Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(_amount)));
            _delta.color   = _amount > 0 ? new Color(0.38f, 1f, 0.66f) : new Color(1f, 0.88f, 0.74f);
            _delta.enabled = true;
        }

        private void AnimateMinionOverlay()
        {
            if(Time.time >= _trailStart && _trailingFill.fillAmount > fillImage.fillAmount)
                _trailingFill.fillAmount = Mathf.MoveTowards(_trailingFill.fillAmount, fillImage.fillAmount, 1.7f * Time.deltaTime);
            if(!_delta.enabled) return;
            float t = Mathf.Clamp01((Time.time - _deltaStart) / 0.65f);
            _delta.rectTransform.anchoredPosition = new Vector2(0, 1.2f + 2.8f * t);
            var color = _delta.color;
            color.a      = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 1, t));
            _delta.color = color;
            if(t >= 1f) _delta.enabled = false;
        }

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
            if(fillImage != null && healthController != null && healthController.TryGetComponent(out _minion))
                CreateMinionOverlay();
        }

        private void OnEnable()
        {
            if(healthController != null)
            {
                if(_minion)
                {
                    _delta.enabled = false;
                    _lastMax       = -1f;
                }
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
                if(_minion)
                {
                    float difference = currentHealth - _lastHealth;
                    bool  changed    = _minion.IsActive && _lastMax == maxHealth && _lastHealth > 0f && difference != 0f;
                    if(changed && difference < 0)
                    {
                        _trailingFill.fillAmount = Mathf.Max(fillImage.fillAmount, _trailingFill.fillAmount);
                        _trailStart              = Time.time + 0.16f;
                    }
                    else if(!changed || difference > 0) _trailingFill.fillAmount = fillAmount;
                    if(changed) ShowChange(difference);
                    _lastHealth = currentHealth;
                    _lastMax    = maxHealth;
                }
                if(_badge != null) fillImage.rectTransform.localScale = new Vector3(fillAmount, 1, 1);
                else fillImage.fillAmount                             = fillAmount;
            }
        }

        private void LateUpdate()
        {
            if(_minion) AnimateMinionOverlay();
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
