using AI;
using Boss;
using Character;
using Character.Network;
using Core.Managers;
using Enums;
using Nexus;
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

        [Header("Camera distance (metres)")]
        [SerializeField] private CanvasGroup visibilityGroup;
        [SerializeField, Min(0)] private float fadeStart;
        [SerializeField, Min(0)] private float fadeEnd;
        [Tooltip("Optional shorter range at full health. Zero uses Fade End.")]
        [SerializeField, Min(0)] private float fullHealthFadeEnd;
        [SerializeField, Min(1)] private float maxDistanceScale = 3f;

        private bool _damaged;
        private float _damageBlend;
        private        Camera      _camera;
        private        MinionSync  _minion;
        private        PlayerSync  _player;
        private NexusController _nexus;
        private GuardianMech _guardian;
        private bool _enraged;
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
            if(!_camera || (visibilityGroup && (_camera.transform.position - transform.position).sqrMagnitude >= fadeEnd * fadeEnd)) return;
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

        [Header("Objective display")]
        [SerializeField] private Image _badge;
        [SerializeField] private Text _level;
        [SerializeField] private RectTransform enrageMarker;

        public void SetTower(Team team, int level)
        {
            if(fillImage == null || _badge == null || _level == null) return;
            _towerTeam = team;
            RefreshColor();
            _level.text = level.ToString();
        }

        private void RefreshColor()
        {
            if(_guardian)
            {
                bool enraged = _guardian.Enraged;
                if(_hasColor && _enraged == enraged) return;
                _hasColor = true;
                _enraged = enraged;
                fillImage.color = enraged ? new Color32(255, 73, 29, 255) : new Color32(255, 163, 37, 255);
                if(_badge) _badge.color = fillImage.color;
                return;
            }

            // Network models and the local team can arrive in either order.
            Team viewer = _gameManager ? _gameManager.LocalPlayerTeam : Team.Neutral;
            Team owner  = _minion ? _minion.Team : _player ? _player.Team : _nexus ? _nexus.Team : _towerTeam;
            if(_hasColor && viewer == _lastViewer && owner == _lastOwner) return;
            _lastViewer = viewer;
            _lastOwner  = owner;
            _hasColor   = true;

            Color color = viewer == Team.Neutral || owner == Team.Neutral
                ? new Color32(180, 185, 196, 255)
                : viewer == owner
                    ? new Color32(57, 224, 131, 255)
                    : new Color32(255, 79, 76, 255);
            fillImage.color = _minion ? Color.Lerp(color, Color.gray, 0.16f) : color;
            if(_badge) _badge.color = fillImage.color;
        }

        private void Awake()
        {
            _camera    = Camera.main;
            _baseScale = transform.localScale;

            if(healthController == null)
                healthController = GetComponentInParent<HealthController>();
            if(!fillImage || !healthController) return;
            if(healthController.TryGetComponent(out _minion)) CreateMinionOverlay();
            else if(_badge)
            {
                if(_level) return;
                if(healthController.TryGetComponent(out _nexus)) return;
                if(healthController.TryGetComponent(out _guardian) && enrageMarker)
                {
                    float threshold = _guardian.EnrageThreshold;
                    enrageMarker.anchorMin = new Vector2(threshold, 0);
                    enrageMarker.anchorMax = new Vector2(threshold, 1);
                }
            }
            else healthController.TryGetComponent(out _player);
        }

        private void OnEnable()
        {
            if(fillImage && (_minion || _player || _badge))
            {
                if(!_guardian && !_gameManager) _gameManager = FindFirstObjectByType<GameManager>();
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
            _damageBlend = _damaged ? 1f : 0f;
            if(visibilityGroup) visibilityGroup.alpha = 0f;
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
            _damaged = maxHealth > 0f && currentHealth < maxHealth;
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

        private bool UpdateVisibility(float distance)
        {
            float end = fadeEnd;
            if(fullHealthFadeEnd > 0f)
            {
                // Blend the range when a minion takes damage or heals to full.
                _damageBlend = Mathf.MoveTowards(_damageBlend, _damaged ? 1f : 0f, Time.deltaTime / 0.15f);
                end = Mathf.Lerp(Mathf.Min(fullHealthFadeEnd, fadeEnd), fadeEnd, _damageBlend);
            }
            float alpha = distance >= end ? 0f : distance <= fadeStart ? 1f :
                Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(fadeStart, end, distance));
            if(visibilityGroup.alpha != alpha) visibilityGroup.alpha = alpha;
            return alpha > 0f;
        }

        private void LateUpdate()
        {
            if(fillImage && (_minion || _player || _badge)) RefreshColor();
            if(_minion) AnimateMinionOverlay();
            transform.localPosition = offset;

            if(!lookAtCamera && !visibilityGroup) return;
            if(_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if(_camera == null)
            {
                if(visibilityGroup) visibilityGroup.alpha = 0f;
                return;
            }
            Vector3 fromCamera = transform.position - _camera.transform.position;
            if(visibilityGroup && !UpdateVisibility(fromCamera.magnitude)) return;
            if(!lookAtCamera) return;
            transform.rotation = _camera.transform.rotation;
            if(!_badge && !_minion && !_player) return;

            float scale = 1f;
            if(maxDistanceScale > 1f)
            {
                float depth = Vector3.Dot(fromCamera, _camera.transform.forward);
                float viewHeight = _camera.orthographic ? 2f * _camera.orthographicSize :
                    2f * depth * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
                scale = Mathf.Clamp(viewHeight * 0.032f, 1f, maxDistanceScale);
            }
            if(!_badge && transform.parent)
                scale /= Mathf.Max(0.01f, Mathf.Abs(transform.parent.lossyScale.x));
            transform.localScale = _baseScale * scale;
        }
    }
}
