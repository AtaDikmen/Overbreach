using System;
using Character;
using Core.Managers;
using Interfaces;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace UI.Pages
{
    // Keep the camera locked while selecting. The two keys refer to the last visible pair.
    internal sealed class PerkPanel : IDisposable
    {
        private readonly CharacterCore   _hero;
        private readonly EconomyManager  _economy;
        private readonly IInputService   _input;
        private readonly VisualElement   _root,                               _fill,                   _choices;
        private readonly Label           _level,                              _xp,                     _prompt;
        private readonly Label[]         _titles              = new Label[2], _details = new Label[2], _history;
        private readonly VisualElement[] _icons               = new VisualElement[2];
        private          int             _shownLevel, _lastXp = -1, _lastCount = -1;
        private          bool            _turkish;

        private static T Add<T>(VisualElement parent, string style) where T : VisualElement, new()
        {
            var item = new T { pickingMode = PickingMode.Ignore };
            item.AddToClassList(style);
            parent.Add(item);
            return item;
        }

        public PerkPanel(VisualElement hud, CharacterCore hero, EconomyManager economy)
        {
            _hero               = hero;
            _history            = new Label[hero.ClassData.PerkTiers.Length];
            _economy            = economy;
            _input              = hero.InputService;
            _root               = Add<VisualElement>(hud, "match-perks");
            _root.style.display = DisplayStyle.None;
            var header = Add<VisualElement>(_root, "perk-header");
            Add<VisualElement>(header, "perk-portrait").style.backgroundImage = new StyleBackground(hero.ClassData.Icon);
            var track = Add<VisualElement>(header, "perk-track");
            var row   = Add<VisualElement>(track, "perk-row");
            _level = Add<Label>(row, "perk-level");
            _xp    = Add<Label>(row, "perk-xp");
            _fill  = Add<VisualElement>(Add<VisualElement>(track, "perk-bar"), "perk-fill");

            _choices = Add<VisualElement>(_root, "perk-choices");
            _prompt  = Add<Label>(_choices, "perk-prompt");
            for(int i = 0; i < 2; i++)
            {
                var card = Add<VisualElement>(_choices, "perk-card");
                Add<Label>(card, "perk-key").text = (i + 1).ToString();
                _icons[i]                         = Add<VisualElement>(card, "perk-icon");
                var text = Add<VisualElement>(card, "perk-copy");
                _titles[i]  = Add<Label>(text, "perk-title");
                _details[i] = Add<Label>(text, "perk-description");
            }
            for(int i = 0; i < _history.Length; i++)
                _history[i] = Add<Label>(_root, "perk-history");
            if(_input != null) _input.OnPerkChoice += Choose;
        }

        public void Tick()
        {
            if(!_hero || !_economy || !_economy.IsPlaying || _hero.Perks == null)
            {
                _root.style.display = DisplayStyle.None;
                return;
            }
            var perks = _hero.Perks;
            if(!perks.AtCap) perks.SetTotalXp(_economy.GetMatchXp(_hero));
            var  locale = LocalizationSettings.SelectedLocale;
            bool tr     = locale != null && locale.Identifier.Code.StartsWith("tr", StringComparison.OrdinalIgnoreCase);
            if(_lastXp == perks.Xp && _lastCount == perks.SelectedCount && _turkish == tr &&
               _root.style.display.value == DisplayStyle.Flex) return;
            _root.style.display    = DisplayStyle.Flex;
            _lastXp                = perks.Xp;
            _lastCount             = perks.SelectedCount;
            _turkish               = tr;
            _level.text            = tr ? $"Seviye {perks.Level}" : $"Level {perks.Level}";
            _xp.text               = perks.AtCap ? (tr ? "SON SEVİYE" : "MAX LEVEL") : $"{perks.LevelXp} / {perks.LevelCost} XP";
            _fill.style.width      = Length.Percent(100f * perks.Progress);
            _choices.style.display = perks.Pending ? DisplayStyle.Flex : DisplayStyle.None;
            _shownLevel            = perks.Pending ? perks.PendingLevel : 0;
            if(perks.Pending)
            {
                _prompt.text = tr ? $"SEVİYE {_shownLevel}   •   BİR GELİŞTİRME SEÇ" : $"LEVEL {_shownLevel}   •   CHOOSE ONE PERK";
                for(int i = 0; i < 2; i++)
                {
                    var perk = perks.Option(i);
                    _titles[i].text                 = tr ? perk.Title : perk.EnglishTitle;
                    _details[i].text                = perk.Describe(tr);
                    _icons[i].style.backgroundImage = new StyleBackground(_hero.CombatSystem.GetSkillIcon(perk.Skill));
                }
            }
            for(int i = 0; i < _history.Length; i++)
            {
                var picked = perks.Selected(i);
                _history[i].style.display = picked == null ? DisplayStyle.None : DisplayStyle.Flex;
                if(picked != null) _history[i].text = $"{i + 2}   •   {(tr ? picked.Title : picked.EnglishTitle)}";
            }
        }

        private void Choose(int slot)
        {
            if(_shownLevel == 0 || !_hero || !_economy || !_economy.IsPlaying ||
               !_hero.StateMachine.InputEnabled || _hero.HealthController.IsDead ||
               Cursor.lockState != CursorLockMode.Locked || _root.panel == null ||
               _root.parent.resolvedStyle.display == DisplayStyle.None) return;

            if(_hero.Perks.TryChoose(_shownLevel, slot)) _shownLevel = 0;
        }

        public void Dispose()
        {
            if(_input != null) _input.OnPerkChoice -= Choose;
            _root.RemoveFromHierarchy();
        }
    }
}
