using System;
using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using PrimeTween;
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
        private readonly VisualElement   _root,                  _progression,            _fill, _choices;
        private readonly Label           _level,                 _xp,                     _prompt;
        private readonly Label[]         _titles = new Label[2], _details = new Label[2], _history;
        private readonly bool            _dragonKnight;
        private readonly Texture2D[]     _forms;
        private readonly Label           _evolutionNote;
        private readonly Label[]         _roles               = new Label[2];
        private readonly VisualElement[] _icons               = new VisualElement[2];
        private          int             _shownLevel, _lastXp = -1, _lastCount = -1;
        private          bool            _turkish;
        private readonly Label           _levelUp;
        private          Tween           _levelTween;

        private static T Add<T>(VisualElement parent, string style) where T : VisualElement, new()
        {
            var item = new T { pickingMode = PickingMode.Ignore };
            item.AddToClassList(style);
            parent.Add(item);
            return item;
        }

        public PerkPanel(VisualElement hud, CharacterCore hero, EconomyManager economy)
        {
            _hero         = hero;
            _dragonKnight = hero.CombatSystem is DragonKnightCombat;
            if(_dragonKnight)
                _forms = new[] { Resources.Load<Texture2D>("EvolutionSoulEater"), Resources.Load<Texture2D>("EvolutionNightmare") };
            _history                                    = new Label[hero.ClassData.PerkTiers.Length];
            _economy                                    = economy;
            _input                                      = hero.InputService;
            _levelUp                                    = hud.Q<Label>("Lbl_LevelUp");
            _root                                       = Add<VisualElement>(hud, "match-perks");
            _root.style.display                         = DisplayStyle.None;
            hud.Q("HeroPortrait").style.backgroundImage = new StyleBackground(hero.ClassData.Icon);
            _progression                                = hud.Q("Progression");
            _level                                      = hud.Q<Label>("Lbl_Level");
            _xp                                         = hud.Q<Label>("Lbl_Xp");
            _fill                                       = hud.Q("XpFill");

            _choices = Add<VisualElement>(_root, "perk-choices");
            _prompt  = Add<Label>(_choices, "perk-prompt");
            for(int i = 0; i < 2; i++)
            {
                var card = Add<VisualElement>(_choices, "perk-card");
                card.AddToClassList(i == 0 ? "first-choice" : "second-choice");
                Add<Label>(card, "perk-key").text = (i + 1).ToString();
                _icons[i]                         = Add<VisualElement>(card, "perk-icon");
                var text                    = Add<VisualElement>(card, "perk-copy");
                if(_dragonKnight) _roles[i] = Add<Label>(text, "evolution-role");
                _titles[i]  = Add<Label>(text, "perk-title");
                _details[i] = Add<Label>(text, "perk-description");
            }
            if(_dragonKnight) _evolutionNote = Add<Label>(_root, "evolution-note");
            for(int i = 0; i < _history.Length; i++)
                _history[i] = Add<Label>(_root, "perk-history");
            if(_input != null) _input.OnPerkChoice += Choose;
        }

        public void Tick()
        {
            if(!_hero || !_economy || !_economy.IsPlaying || _hero.Perks == null)
            {
                _root.style.display = _progression.style.display = DisplayStyle.None;
                return;
            }
            var perks         = _hero.Perks;
            int previousLevel = perks.Level;
            if(!perks.AtCap) perks.SetTotalXp(_economy.GetMatchXp(_hero));
            var  locale = LocalizationSettings.SelectedLocale;
            bool tr     = locale != null && locale.Identifier.Code.StartsWith("tr", StringComparison.OrdinalIgnoreCase);
            if(perks.Level > previousLevel) ShowLevelUp(perks.Level, tr);
            if(_lastXp == perks.Xp && _lastCount == perks.SelectedCount && _turkish == tr &&
               _root.style.display.value == DisplayStyle.Flex) return;
            _root.style.display    = _progression.style.display = DisplayStyle.Flex;
            _lastXp                = perks.Xp;
            _lastCount             = perks.SelectedCount;
            _turkish               = tr;
            _level.text            = tr ? $"Seviye {perks.Level}" : $"Level {perks.Level}";
            _xp.text               = perks.AtCap ? (tr ? "SON SEVİYE" : "MAX LEVEL") : $"{perks.LevelXp} / {perks.LevelCost} XP";
            _fill.style.width      = Length.Percent(100f * perks.Progress);
            _choices.style.display = perks.Pending ? DisplayStyle.Flex : DisplayStyle.None;
            _shownLevel            = perks.Pending ? perks.PendingLevel : 0;
            bool evolution = _dragonKnight && _shownLevel == 4;
            _root.EnableInClassList("evolving", evolution);
            if(_dragonKnight)
            {
                _evolutionNote.style.display = perks.Level >= 3 && perks.SelectedCount < 3 ? DisplayStyle.Flex : DisplayStyle.None;
                _evolutionNote.text = evolution
                    ? (tr ? "Seçtiğin ejderha bu maçta sonraki tüm dönüşümlerinde geçerli." : "Your choice replaces Terror Bringer on every future transformation this match.")
                    : (tr ? "4. seviyede iki ejderhadan birine evrimleşeceksin." : "At level 4, choose between two dragon evolutions.");
            }
            if(perks.Pending)
            {
                _prompt.text = tr ? $"SEVİYE {_shownLevel}   •   BİR GELİŞTİRME SEÇ" : $"LEVEL {_shownLevel}   •   CHOOSE ONE PERK";
                if(evolution) _prompt.text = tr ? "SEVİYE 4   /   EJDERHANI SEÇ" : "LEVEL 4   /   CHOOSE YOUR DRAGON";
                for(int i = 0; i < 2; i++)
                {
                    var perk = perks.Option(i);
                    _titles[i].text  = tr ? perk.Title : perk.EnglishTitle;
                    _details[i].text = perk.Describe(tr);
                    if(evolution)
                    {
                        _roles[i].text                  = i == 0 ? (tr ? "MENZİLLİ" : "RANGED") : (tr ? "YAKIN DÖVÜŞ" : "MELEE");
                        _icons[i].style.backgroundImage = new StyleBackground(_forms[i]);
                    }
                    else _icons[i].style.backgroundImage = new StyleBackground(_hero.CombatSystem.GetSkillIcon(perk.Skill));
                }
            }
            for(int i = 0; i < _history.Length; i++)
            {
                var picked = perks.Selected(i);
                _history[i].style.display = evolution || picked == null ? DisplayStyle.None : DisplayStyle.Flex;
                if(_dragonKnight && i == 2 && picked != null)
                {
                    int index = picked == _hero.ClassData.PerkTiers[2].Left ? 0 : 1;
                    _history[i].AddToClassList("evolved");
                    _history[i].text        = tr ? $"R   •   {picked.Title}" : $"R   •   {picked.EnglishTitle}";
                    _history[i].style.color = index == 0 ? new Color(0.45f, 0.89f, 1) : new Color(1, 0.64f, 0.35f);
                }
                else if(picked != null) _history[i].text = $"{i + 2}   •   {(tr ? picked.Title : picked.EnglishTitle)}";
            }
        }

        private void ShowLevelUp(int level, bool tr)
        {
            _hero.AudioPool?.PlayLocalSound(SoundType.UI_LevelUp, Vector3.zero);
            _levelTween.Stop();
            _levelUp.text = tr ? $"SEVİYE ATLADIN!   •   {level}" : $"LEVEL UP!   •   {level}";
            if(_dragonKnight && level == 4)
                _levelUp.text = tr ? "EJDERHA EVRİMİ AÇILDI" : "DRAGON EVOLUTION UNLOCKED";
            _levelTween = Tween.Custom(0f, 2.5f, 2.5f, onValueChange: t =>
            {
                _levelUp.style.opacity   = Mathf.Clamp01((2.5f - t) / 0.5f);
                _levelUp.style.translate = new Translate(0, 20f * (1f - Mathf.Clamp01(t / 0.2f)));
            }, ease: Ease.Linear);
        }

        private void Choose(int slot)
        {
            if(_shownLevel == 0 || !_hero || !_economy || !_economy.IsPlaying ||
               !_hero.StateMachine.InputEnabled || _hero.HealthController.IsDead ||
               Cursor.lockState != CursorLockMode.Locked || _root.panel == null ||
               _root.parent.resolvedStyle.display == DisplayStyle.None) return;

            if(!_hero.Perks.TryChoose(_shownLevel, slot)) return;
            if(_dragonKnight && _shownLevel == 4)
            {
                var selected = _hero.Perks.Selected(2);
                _hero.AudioPool?.PlayLocalSound(SoundType.Sfx_Golem_Growl, Vector3.zero);
                _levelTween.Stop();
                _levelUp.text = _turkish ? $"YENİ EJDERHA   •   {selected.Title}" : $"NEW DRAGON   •   {selected.EnglishTitle}";
                _levelTween = Tween.Custom(0f, 2.5f, 2.5f, onValueChange: t =>
                    _levelUp.style.opacity = Mathf.Clamp01((2.5f - t) * 2), ease: Ease.Linear);
            }
            _shownLevel = 0;
        }

        public void Dispose()
        {
            _levelTween.Stop();
            _levelUp.style.opacity = 0;
            if(_input != null) _input.OnPerkChoice -= Choose;
            _root.RemoveFromHierarchy();
        }
    }
}
