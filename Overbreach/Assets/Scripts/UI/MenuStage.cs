using System;
using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace UI
{
    // Only presentation data lives here. Lobby and gameplay own the actual class choice.
    public sealed class MenuStage : MonoBehaviour
    {
        [Serializable]
        public class Hero
        {
            public string key;
            public Animator model;
            public Sprite portrait;
            public AnimationClip gesture;
        }

        [SerializeField] private Camera view;
        [SerializeField] private Transform plinth;
        [SerializeField] private Hero[] heroes;
        [SerializeField] private Transform displayStage;
        private Transform _preview;
        private const string Preference = "Overbreach.Menu.Hero";
        private readonly List<Animator> _party = new();
        private readonly List<string> _partyKeys = new();
        private Vector3 _home;
        private Quaternion _orientation;
        private UIPageType _page;
        private Animator _hero;
        private AnimatorOverrideController _controller;
        private float _yaw;
        public IReadOnlyList<Hero> Heroes => heroes;
        public int Index { get; private set; }
        public event Action Changed;

        private void Awake()
        {
            _home = view.transform.position;
            _orientation = view.transform.rotation;
            plinth.gameObject.SetActive(false);
            displayStage.gameObject.SetActive(false);
            string saved = PlayerPrefs.GetString(Preference);
            Select(Mathf.Max(0, Array.FindIndex(heroes, h => h.key == saved)), false);
        }

        public void Select(int index, bool remember = true)
        {
            index = (index + heroes.Length) % heroes.Length;
            if (_hero && index == Index) { Gesture(); return; }
            if (_hero)
            {
                _hero.gameObject.SetActive(false);
                Destroy(_hero.gameObject);
                Destroy(_controller);
            }

            Index = index;
            var data = heroes[index];
            _hero = Instantiate(data.model, plinth.position, plinth.rotation, transform);
            _hero.name = data.key;
            _controller = new AnimatorOverrideController(data.model.runtimeAnimatorController);
            _controller["HumanM@CombatIdle1H01"] = data.gesture;
            _hero.runtimeAnimatorController = _controller;
            _hero.updateMode = AnimatorUpdateMode.UnscaledTime;
            _hero.transform.localScale = Vector3.one * .84f;
            _yaw = 0;
            if (remember)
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
            if (_hero && _hero.isActiveAndEnabled)
                _hero.CrossFadeInFixedTime("Base Layer.Raise sword", .22f, 0, 0);
        }

        public void Open(UIPageType page)
        {
            _page = page;
            _hero.gameObject.SetActive(page != UIPageType.Lobby && page != UIPageType.Loadout);
            displayStage.gameObject.SetActive(page == UIPageType.Loadout);
            if (page != UIPageType.Lobby) SetParty(Array.Empty<string>());
        }

        public void PreviewItem(string id)
        {
            var next = string.IsNullOrEmpty(id) ? null : displayStage.Find("Models/" + id);
            if (_preview == next) return;
            if (_preview) _preview.gameObject.SetActive(false);
            _preview = next;
            if (!_preview) return;
            foreach (var animator in _preview.GetComponentsInChildren<Animator>(true))
                animator.fireEvents = false;
            _preview.gameObject.SetActive(true);
        }

        public void SetParty(IReadOnlyList<string> members)
        {
            for (int i = _party.Count - 1; i >= 0; i--)
            {
                if (i < members.Count && members[i] == _partyKeys[i]) continue;
                Destroy(_party[i].runtimeAnimatorController);
                Destroy(_party[i].gameObject);
                _party.RemoveAt(i);
                _partyKeys.RemoveAt(i);
            }
            for (int i = 0; i < members.Count; i++)
            {
                if (i < _partyKeys.Count && _partyKeys[i] == members[i]) continue;
                var data = Array.Find(heroes, h => h.key == members[i]) ?? heroes[Index];
                var actor = Instantiate(data.model, transform);
                var controller = new AnimatorOverrideController(data.model.runtimeAnimatorController);
                controller["HumanM@CombatIdle1H01"] = data.gesture;
                actor.runtimeAnimatorController = controller;
                actor.transform.localScale = Vector3.one * .52f;
                _party.Insert(i, actor);
                _partyKeys.Insert(i, data.key);
            }
            for (int i = 0; i < _party.Count; i++)
            {
                float x = i - (_party.Count - 1) * .5f;
                _party[i].transform.SetPositionAndRotation(new Vector3(462.76f + x * .51f, plinth.position.y, 298.4f + Mathf.Abs(x) * .24f),
                    Quaternion.Euler(0, 180 + x * 14, 0));
            }
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float blend = 1 - Mathf.Exp(-7 * dt);
            bool profile = _page == UIPageType.UserProfile;
            bool table = _page == UIPageType.Loadout;
            var target = _home;
            var rotation = _orientation;
            if (_page == UIPageType.Lobby) rotation = Quaternion.Euler(15, 357, 0);
            if (profile) target += new Vector3(.25f, -.18f, 1.55f);
            if (table)
            {
                target = displayStage.position + new Vector3(0, .84f, -4.05f);
                rotation = Quaternion.Euler(4, 0, 0);
            }
            view.transform.position = Vector3.Lerp(view.transform.position, target, blend);
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation, rotation, blend);
            if (_hero.gameObject.activeSelf)
            {
                float offset = Mathf.Clamp(view.aspect / (16f / 9), .48f, 1.55f);
                var anchor = plinth.position;
                anchor.x = _home.x - .23f + 1.11f * offset;
                anchor.z += .59f;
                _hero.transform.position = anchor;
                _hero.transform.rotation = plinth.rotation * Quaternion.Euler(0, _yaw, 0);
            }
        }

        private void OnDestroy()
        {
            if (_controller) Destroy(_controller);
            foreach (var actor in _party)
                if (actor) Destroy(actor.runtimeAnimatorController);
        }
    }
}
