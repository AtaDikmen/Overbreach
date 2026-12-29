using System;
using System.Collections.Generic;
using Enums;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UI
{
    // Only presentation data lives here. Lobby and gameplay own the actual class choice.
    public sealed class MenuStage : MonoBehaviour
    {
        [Serializable]
        public class Hero
        {
            public string        key;
            public Animator      model;
            public Sprite        portrait;
            public AnimationClip gesture;
        }

        [SerializeField] private Camera       view;
        [SerializeField] private Transform    plinth;
        [SerializeField] private Hero[]       heroes;
        [SerializeField] private Transform    displayStage;
        [SerializeField] private GameObject   torch;
        [SerializeField] private Shader       moteShader;
        [SerializeField] private Volume       sunsetVolume;
        private                  SunsetCourt  _court;
        private                  DepthOfField _focus;
        private                  int          _savedIndex;
        private                  Vector3      _startPosition;
        private                  Quaternion   _startRotation;
        private                  float        _transition = 1;
        private                  Vector2      _mouse;
        private                  Transform    _preview;
        private                  Quaternion   _previewRest;
        private                  Vector3      _previewScale, _previewPosition;
        private                  Transform    _dial;

        public void TurnPreview(float degrees)
        {
            if(_page == UIPageType.FieldGuide && !_preview) Rotate(degrees);
            else if((_page == UIPageType.Loadout || _page == UIPageType.FieldGuide) && _preview)
            {
                _preview.Rotate(Vector3.up, degrees, Space.World);
                if(_dial) _dial.Rotate(Vector3.up, degrees, Space.World);
            }
        }
        private const    string                     Preference = "Overbreach.Menu.Hero";
        private const    int                        Seats      = Core.Managers.LobbyManager.TeamCapacity;
        private readonly Animator[]                 _party     = new Animator[Seats * 2];
        private readonly string[]                   _partyKeys = new string[Seats * 2];
        private          Vector3                    _home;
        private          Quaternion                 _orientation;
        private          UIPageType                 _page;
        private          Animator                   _hero;
        private          AnimatorOverrideController _controller;
        private          float                      _yaw;
        public           IReadOnlyList<Hero>        Heroes => heroes;
        public           int                        Index  { get; private set; }
        public event Action                         Changed;

        private void Awake()
        {
            _home          = view.transform.position;
            _orientation   = view.transform.rotation;
            _startPosition = _home;
            _startRotation = _orientation;
            _court         = new SunsetCourt(transform, torch, moteShader, plinth.position);
            if(sunsetVolume) sunsetVolume.profile.TryGet(out _focus);
            plinth.gameObject.SetActive(false);
            displayStage.gameObject.SetActive(false);
            string saved = PlayerPrefs.GetString(Preference);
            Select(Mathf.Max(0, Array.FindIndex(heroes, h => h.key == saved)), false);
        }

        public void Select(int index, bool remember = true)
        {
            index = (index + heroes.Length) % heroes.Length;
            if(_hero && index == Index)
            {
                Gesture();
                return;
            }
            if(_hero)
            {
                _hero.gameObject.SetActive(false);
                Destroy(_hero.gameObject);
                Destroy(_controller);
            }

            Index = index;
            var data = heroes[index];
            _hero                                = Instantiate(data.model, plinth.position, plinth.rotation, transform);
            _hero.name                           = data.key;
            _controller                          = new AnimatorOverrideController(data.model.runtimeAnimatorController);
            _controller["HumanM@CombatIdle1H01"] = data.gesture;
            _hero.runtimeAnimatorController      = _controller;
            _hero.updateMode                     = AnimatorUpdateMode.UnscaledTime;
            _hero.transform.localScale           = Vector3.one * .89f;
            _yaw                                 = 0;
            _hero.fireEvents                     = false;
            PositionHero();
            _court.AddContactShadow(_hero.transform);
            if(remember)
            {
                PlayerPrefs.SetString(Preference, data.key);
                PlayerPrefs.Save();
                Gesture();
            }
            Changed?.Invoke();
        }

        public void Rotate(float degrees) => _yaw += degrees;

        public void Gesture()
        {
            if(_hero && _hero.isActiveAndEnabled)
                _hero.CrossFadeInFixedTime("Base Layer.Raise sword", .22f, 0, 0);
        }

        public void Open(UIPageType page)
        {
            if(_page == UIPageType.FieldGuide && page != UIPageType.FieldGuide && _savedIndex != Index)
                Select(_savedIndex, false);
            if(page == UIPageType.FieldGuide && _page != page) _savedIndex = Index;
            if(_page == UIPageType.FieldGuide && page != _page) _yaw       = 0;
            if(_page == UIPageType.UserProfile && page != _page) _yaw      = 0;
            _page = page;
            _court.SetLobby(page == UIPageType.Lobby);
            BeginMove();
            if(page != UIPageType.Loadout) PreviewItem(null);
            _hero.gameObject.SetActive(page != UIPageType.Lobby && page != UIPageType.Loadout);
            displayStage.gameObject.SetActive(page == UIPageType.Loadout);
            if(page != UIPageType.Lobby) SetParty(Array.Empty<string>(), Array.Empty<string>());
        }

        public void Inspect(string heroKey, string itemId)
        {
            if(_page != UIPageType.FieldGuide) return;
            bool item = !string.IsNullOrEmpty(itemId);
            if(displayStage.gameObject.activeSelf != item) BeginMove();
            displayStage.gameObject.SetActive(item);
            _hero.gameObject.SetActive(!item);
            PreviewItem(itemId);
            if(item) return;
            int index = Array.FindIndex(heroes, hero => hero.key == heroKey);
            if(index >= 0 && Index != index) Select(index, false);
        }

        private void BeginMove()
        {
            _startPosition = view.transform.position;
            _startRotation = view.transform.rotation;
            _transition    = 0;
        }

        public void PreviewItem(string id)
        {
            var  next     = string.IsNullOrEmpty(id) ? null : displayStage.Find("Models/" + id);
            bool showcase = _page == UIPageType.Loadout || _page == UIPageType.FieldGuide;
            if(showcase && next && !_dial)
                _dial = _court.CreateDial(displayStage);
            if(_dial) _dial.gameObject.SetActive(showcase && next);
            if(_preview == next) return;
            if(_dial) _dial.localRotation = Quaternion.identity;
            if(_preview)
            {
                _preview.localRotation = _previewRest;
                _preview.localScale    = _previewScale;
                _preview.localPosition = _previewPosition;
                _preview.gameObject.SetActive(false);
            }
            _preview = next;
            if(!_preview) return;
            _previewRest     = _preview.localRotation;
            _previewScale    = _preview.localScale;
            _previewPosition = _preview.localPosition;
            if(_page == UIPageType.FieldGuide) ApplyGuideScale(id);
            foreach(var animator in _preview.GetComponentsInChildren<Animator>(true))
                animator.fireEvents = false;
            _preview.gameObject.SetActive(true);
        }

        private void ApplyGuideScale(string id)
        {
            // Resources/Minions root scale times visual child scale, divided by the
            // corresponding display child scale. Keep gameplay prefabs out of menu memory.
            const float miniature = .216f;
            float scale = id switch
                          {
                              "unit_golem"        => 2.016149f,
                              "unit_healerdrone"  => 1f,
                              "unit_caraxes"      => .6f,
                              "unit_commander"    => 1.24f,
                              "unit_sharpshooter" => 1.12f,
                              "unit_assassin"     => 1.1f,
                              "unit_berserker"    => 1.32f,
                              _                   => 0f
                          };
            if(scale <= 0) return;
            _preview.localScale = Vector3.one * (miniature * scale);
            if(id == "unit_healerdrone")
            {
                // The drone hovers at 4 units in a match, versus 2.55 in the display prefab.
                var position = _previewPosition;
                position.y             = (4f - _preview.GetChild(0).localPosition.y) * miniature;
                _preview.localPosition = position;
            }
        }

        public void SetParty(IReadOnlyList<string> blue, IReadOnlyList<string> red)
        {
            int largest = Mathf.Max(blue.Count, red.Count);
            for(int i = 0; i < _party.Length; i++)
            {
                bool   left = i < Seats;
                var    team = left ? blue : red;
                int    seat = i % Seats;
                string key  = seat < team.Count ? team[seat] : null;
                if(_partyKeys[i] != key)
                {
                    if(_party[i])
                    {
                        _party[i].gameObject.SetActive(false);
                        Destroy(_party[i].runtimeAnimatorController);
                        Destroy(_party[i].gameObject);
                        _party[i] = null;
                    }
                    _partyKeys[i] = key;
                    if(key == null) continue;
                    var data = Array.Find(heroes, hero => hero.key == key);
                    if(data == null) continue;
                    var actor      = _party[i] = Instantiate(data.model, transform);
                    var controller = new AnimatorOverrideController(data.model.runtimeAnimatorController);
                    controller["HumanM@CombatIdle1H01"] = data.gesture;
                    actor.runtimeAnimatorController     = controller;
                    actor.updateMode                    = AnimatorUpdateMode.UnscaledTime;
                    actor.fireEvents                    = false;
                    _court.AddContactShadow(actor.transform);
                    _court.AddTeamRing(actor.transform, left);
                }
                if(!_party[i]) continue;
                // The back rank looks through the gaps between the front two heroes.
                int   side                        = left ? -1 : 1;
                bool  back                        = largest >= 3 && seat >= 2;
                float x                           = largest == 1 ? .51f : back ? .22f + (seat - 2) * .425f : .37f + seat * .45f;
                if(blue.Count + red.Count == 1) x = 0;
                if(back && team.Count == 3) x     = .68f;
                if(back && team.Count == 4) x     = .39f + (seat - 2) * .58f;
                float z                           = back         ? .15f : largest < 3  ? -.99f : -1.09f;
                float size                        = largest == 1 ? .50f : largest == 2 ? .37f : .31f;
                var   pos                         = new Vector3(_home.x + side * x, plinth.position.y, plinth.position.z + z);
                _party[i].transform.SetPositionAndRotation(pos, Quaternion.Euler(0, 180 + side * 27, 0));
                _party[i].transform.localScale = Vector3.one * size;
            }
        }

        public bool TryGetSeatPosition(int seat, out Vector3 position)
        {
            position = default;
            if(_page != UIPageType.Lobby || seat < 0 || seat >= _party.Length || !_party[seat]) return false;
            var actor = _party[seat].transform;
            position = view.WorldToViewportPoint(actor.position + Vector3.up * (2.12f * actor.localScale.y));
            return position.z > 0;
        }

        private void PositionHero()
        {
            float aspect = Mathf.Clamp(view.aspect / (16f / 9), .48f, 1.55f);
            var   anchor = plinth.position;
            anchor.x =  _home.x - .28f + 1.04f * aspect;
            anchor.z += .38f;
            _hero.transform.SetPositionAndRotation(anchor, plinth.rotation * Quaternion.Euler(0, _yaw, 0));
        }

        private void LateUpdate()
        {
            UpdateView(Time.unscaledDeltaTime, Time.unscaledTime);
        }

        private void UpdateView(float dt, float time)
        {
            if(_hero.gameObject.activeSelf) PositionHero();
            _court.Tick(time, _hero.transform.position);
            var   target   = _home;
            var   rotation = _orientation;
            bool  guide    = _page == UIPageType.FieldGuide;
            bool  settings = _page == UIPageType.Settings;
            float fit      = Mathf.Min(1, view.aspect / (16f / 9));
            if(displayStage.gameObject.activeSelf)
            {
                target   = displayStage.position + new Vector3(guide ? .14f : 0, 1.05f, -(guide ? 4.21f : 4.42f) / fit);
                rotation = Quaternion.Euler((guide ? 8.8f : 9.9f) * fit, 0, 0);
            }
            else if(guide)
            {
                target.x = _hero.transform.position.x + .14f;
                target.z = _hero.transform.position.z - 5.35f / fit;
                rotation = Quaternion.Euler(8.55f * fit, 0, 0);
            }
            else if(_page == UIPageType.UserProfile)
            {
                target.x = _hero.transform.position.x - 1.36f;
                target.z = _hero.transform.position.z - 4.65f / fit;
                rotation = Quaternion.Euler(10.5f * fit, 0, 0);
            }
            else if(_page == UIPageType.Lobby)
            {
                // Dolly back along the viewing axis on narrower screens.
                rotation =  Quaternion.Euler(26.4f, 0, 0);
                target.y += .45f;
                target   -= rotation * Vector3.forward * (5.3f * (1 / fit - 1));
            }
            else if(_page == UIPageType.MainMenu)
            {
                rotation *= Quaternion.Euler(.85f, 0, 0);
                Vector2 cursor = Vector2.zero;
                if(Mouse.current != null && Application.isFocused)
                {
                    var pos = Mouse.current.position.ReadValue();
                    cursor = Vector2.ClampMagnitude(new Vector2(pos.x / Mathf.Max(Screen.width, 1),
                        pos.y / Mathf.Max(Screen.height, 1)) * 2 - Vector2.one, 1);
                }
                _mouse = Vector2.Lerp(_mouse, cursor, 1 - Mathf.Exp(-4 * dt));
                target += new Vector3(.047f * _mouse.x + .022f * Mathf.Sin(time * .41f),
                    .026f * _mouse.y + .012f * Mathf.Sin(time * .67f), .035f * Mathf.Cos(time * .33f));
            }

            _transition = Mathf.Min(1, _transition + dt / .62f);
            float t = Mathf.SmoothStep(0, 1, _transition);
            view.transform.SetPositionAndRotation(Vector3.Lerp(_startPosition, target, t),
                Quaternion.Slerp(_startRotation, rotation, t));
            if(_focus)
            {
                float blend = 1 - Mathf.Exp(-8 * dt);
                _focus.gaussianStart.value     = Mathf.Lerp(_focus.gaussianStart.value, settings ? .5f : 7, blend);
                _focus.gaussianEnd.value       = Mathf.Lerp(_focus.gaussianEnd.value, settings ? 4 : 46, blend);
                _focus.gaussianMaxRadius.value = Mathf.Lerp(_focus.gaussianMaxRadius.value, settings ? 1.45f : .55f, blend);
            }
        }

        private void OnDestroy()
        {
            _court?.Dispose();
            if(_controller) Destroy(_controller);
            foreach(var actor in _party)
                if(actor)
                    Destroy(actor.runtimeAnimatorController);
        }
    }
}
