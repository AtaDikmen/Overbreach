using AI;
using Character;
using Character.Network;
using Core.Managers;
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

        private        Camera      _camera;
        private        MinionSync  _minion;
        private        PlayerSync  _player;
        private static GameManager _gameManager;
        private        Team        _towerTeam;
        private        Team        _lastViewer, _lastOwner;
        private        bool        _hasColor;
        private        Vector3     _baseScale;
        private        Image       _trailingFill;
        private        Text        _delta;
        private        float       _lastHealth, _lastMax, _trailStart, _deltaStart, _amount;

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
            _delta.rectTransform.localScale = Vector3.one * 0.045f;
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
            float trail  = _trailingFill.rectTransform.localScale.x;
            float health = fillImage.rectTransform.localScale.x;
            if(Time.time >= _trailStart && trail > health)
                SetWidth(_trailingFill, Mathf.MoveTowards(trail, health, 1.7f * Time.deltaTime));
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
            _towerTeam = team;
            RefreshColor();
            _level.text = level.ToString();
        }

        private void RefreshColor()
        {
            // Network models and the local team can arrive in either order.
            Team viewer = _gameManager ? _gameManager.LocalPlayerTeam : Team.Neutral;
            Team owner  = _minion ? _minion.Team : _player ? _player.Team : _towerTeam;
            if(_hasColor && viewer == _lastViewer && owner == _lastOwner) return;
            _lastViewer = viewer;
            _lastOwner  = owner;
            _hasColor   = true;

            fillImage.color = viewer == Team.Neutral || owner == Team.Neutral
                ? new Color32(180, 185, 196, 255)
                : viewer == owner
                    ? new Color32(57, 224, 131, 255)
                    : new Color32(255, 79, 76, 255);
            if(_badge) _badge.color = fillImage.color;
        }

        private void Awake()
        {
            _camera    = Camera.main;
            _baseScale = transform.localScale;

            if(healthController == null)
                healthController = GetComponentInParent<HealthController>();
            if(fillImage != null && healthController != null && healthController.TryGetComponent(out _minion))
                CreateMinionOverlay();
            else if(healthController) healthController.TryGetComponent(out _player);
        }

        private void OnEnable()
        {
            if(fillImage && (_minion || _player || _badge))
            {
                if(!_gameManager) _gameManager = FindFirstObjectByType<GameManager>();
                RefreshColor();
            }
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

        private static void SetWidth(Image image, float fraction)
        {
            image.rectTransform.localScale = new Vector3(fraction, 1, 1);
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
                        SetWidth(_trailingFill, Mathf.Max(fillImage.rectTransform.localScale.x, _trailingFill.rectTransform.localScale.x));
                        _trailStart = Time.time + 0.16f;
                    }
                    else if(!changed || difference > 0) SetWidth(_trailingFill, fillAmount);
                    if(changed) ShowChange(difference);
                    _lastHealth = currentHealth;
                    _lastMax    = maxHealth;
                }
                if(fillImage.type == Image.Type.Filled) fillImage.fillAmount = fillAmount;
                else SetWidth(fillImage, fillAmount);
            }
        }

        private void LateUpdate()
        {
            if(fillImage && (_minion || _player || _badge)) RefreshColor();
            if(_minion) AnimateMinionOverlay();
            transform.localPosition = offset;

            if(!lookAtCamera) return;
            if(_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if(_camera == null) return;
            transform.rotation = _camera.transform.rotation;
            if(!_badge && !_minion && !_player) return;

            // Match the tower's distance response without inheriting a giant or tiny unit's scale.
            float depth = Vector3.Dot(transform.position - _camera.transform.position, _camera.transform.forward);
            float viewHeight = _camera.orthographic ? 2f * _camera.orthographicSize :
                2f * depth * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float scale = Mathf.Clamp(viewHeight * 0.032f, 1f, 3f);
            if(!_badge && transform.parent)
                scale /= Mathf.Max(0.01f, Mathf.Abs(transform.parent.lossyScale.x));
            transform.localScale = _baseScale * scale;
        }
    }
}
