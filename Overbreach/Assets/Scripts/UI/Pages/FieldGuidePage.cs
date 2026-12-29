using Character.Combat;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class FieldGuidePage : UIPage
    {
        public override         UIPageType                                            PageType => UIPageType.FieldGuide;
        private readonly static string[]                                              Categories = { "Classes", "Units", "Towers" };
        private readonly        Button[]                                              _tabs      = new Button[3];
        private                 UIManager                                             _ui;
        private                 GameContentRegistry                                   _content;
        private                 VisualElement                                         _root;
        private                 ScrollView                                            _catalog, _details;
        private                 Button                                                _selected;
        private                 int                                                   _tab;
        private readonly        int[]                                                 _positions = new int[3];
        private                 bool                                                  _perks;
        private readonly        System.Collections.Generic.Dictionary<string, string> _strings = new();
        private                 int                                                   _languageVersion;
        private static          bool                                                  Tr => SkillReadout.Turkish;

        [Inject]
        public void Construct(GameContentRegistry content, UIManager ui)
        {
            _content = content;
            _ui      = ui;
        }

        private void Awake()
        {
            var document = uiDocument.rootVisualElement;
            MenuLayout.Fit(document, "Board", 1280, 720);
            _root                                      =  document.Q("Root");
            _root.Q("Curtain").generateVisualContent   += ctx => MenuLayout.DrawCurtain(ctx, true);
            _root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            MenuLayout.BindRotation(_root.Q("TurnModel"), degrees => _ui.Stage?.TurnPreview(degrees));
            _catalog                            =  _root.Q<ScrollView>("Catalog");
            _details                            =  _root.Q<ScrollView>("Details");
            _root.Q<Button>("Btn_Back").clicked += () => _ui.GoBack();
            _root.Q<Button>("Previous").clicked += () => Browse(-1);
            _root.Q<Button>("Next").clicked     += () => Browse(1);
            for(int i = 0; i < Categories.Length; i++)
            {
                int tab = i;
                _tabs[i]         =  _root.Q<Button>(Categories[i]);
                _tabs[i].clicked += () => SwitchTab(tab);
            }
            Hide();
        }

        public override void Show()
        {
            base.Show();
            SwitchTab(_tab);
        }

        protected override async UniTask TranslateUIAsync()
        {
            int version    = ++_languageVersion;
            var translated = new System.Collections.Generic.Dictionary<string, string>();

            async UniTask Fetch(LocalizationTable table, string key)
            {
                if(!string.IsNullOrEmpty(key))
                    translated[key] = await LocalizationService.GetLocalizedStringAsync(table, key);
            }

            await Fetch(LocalizationTable.General, "Back");
            foreach(var category in Categories) await Fetch(LocalizationTable.Menu, category);
            foreach(var hero in _content.AllClasses)
                if(hero)
                    await Fetch(LocalizationTable.General, hero.NameKey);
            foreach(var unit in _content.AllUnits)
            {
                if(!unit) continue;
                await Fetch(LocalizationTable.InGame, unit.NameKey);
                await Fetch(LocalizationTable.InGame, unit.DescriptionKey);
            }
            foreach(var tower in _content.AllTowers)
            {
                if(!tower) continue;
                await Fetch(LocalizationTable.InGame, tower.NameKey);
                await Fetch(LocalizationTable.InGame, tower.DescriptionKey);
            }
            if(!this || version != _languageVersion) return;
            _strings.Clear();
            foreach(var pair in translated) _strings[pair.Key] = pair.Value;
            if(_root.style.display.value == DisplayStyle.Flex) SwitchTab(_tab);
        }

        private string Local(string key) => key != null && _strings.TryGetValue(key, out var value) ? value : key ?? "";

        private void SwitchTab(int tab)
        {
            _tab                              = tab;
            _root.Q<Label>("GuideTitle").text = Tr ? "Rehber" : "Field Guide";
            _root.Q<Label>("BackText").text   = Local("Back");
            _root.Q<Label>("SpinHint").text   = Tr ? "Döndürmek için sürükle" : "Drag to rotate";
            for(int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].text = Local(Categories[i]);
                _tabs[i].EnableInClassList("selected", i == tab);
            }
            _catalog.Clear();
            _catalog.scrollOffset = Vector2.zero;
            _selected             = null;
            _catalog.EnableInClassList("units", tab == 1);
            _catalog.EnableInClassList("compact", tab == 0);
            _catalog.EnableInClassList("blueprints", tab == 2);
            _details.EnableInClassList("units", tab == 1);
            if(tab == 0)
            {
                foreach(var hero in _content.AllClasses)
                    if(hero)
                        AddCard(hero.NameKey, hero.Icon, hero);
            }
            else if(tab == 1)
            {
                foreach(var unit in _content.AllUnits)
                    if(unit)
                        AddCard(unit.NameKey, unit.Icon, unit);
            }
            else
            {
                foreach(var tower in _content.AllTowers)
                    if(tower)
                        AddCard(tower.NameKey, tower.Icon, tower);
            }
            _root.Q<Label>("Count").text = _catalog.contentContainer.childCount.ToString("00");
            Browse(0);
        }

        private void AddCard(string key, Sprite icon, ScriptableObject data)
        {
            var card = new Button { name = key, userData = data };
            card.AddToClassList("entry");
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("art");
            art.style.backgroundImage = new StyleBackground(icon);
            var frame = Box(card, "frame-art");
            frame.pickingMode = PickingMode.Ignore;
            frame.Add(art);
            // Match visible silhouette heights at 14 px per world unit, including sprite padding.
            if(data is MinionData unit)
                art.style.height = unit.Type switch
                                   {
                                       MinionType.Golem        => 77,
                                       MinionType.Healer       => 60,
                                       MinionType.Caraxes      => 102,
                                       MinionType.Commander    => 42,
                                       MinionType.Sharpshooter => 31,
                                       MinionType.Assassin     => 29,
                                       MinionType.Berserker    => 36,
                                       _                       => 78
                                   };
            var label = new Label(Local(key)) { pickingMode = PickingMode.Ignore };
            card.tooltip = label.text;
            card.Add(label);
            _catalog.Add(card);
            card.clicked += () => Select(card);
        }

        private void Browse(int direction)
        {
            var list = _catalog.contentContainer;
            if(list.childCount == 0) return;
            int index = (_positions[_tab] + direction + list.childCount) % list.childCount;
            Select((Button)list[index]);
            if(direction != 0) _catalog.ScrollTo(_selected);
        }

        private void Select(Button card)
        {
            _selected?.RemoveFromClassList("chosen");
            _selected = card;
            card.AddToClassList("chosen");
            var list = _catalog.contentContainer;
            _positions[_tab]                    = list.IndexOf(card);
            _root.Q<Label>("Index").text        = $"{_positions[_tab] + 1:00}   /   {list.childCount:00}";
            _root.Q<Label>("SelectedName").text = card.tooltip;
            _root.Q("Vitals").Clear();
            _details.Clear();
            _details.scrollOffset = Vector2.zero;
            var section = _root.Q<Label>("Section");
            switch(card.userData)
            {
                case CharacterClassData hero:
                    _ui.Stage?.Inspect(hero.NameKey, null);
                    section.text = Tr ? "Sınıf Profili" : "Class Profile";
                    Vitals(hero.Stats);
                    HeroDetails(hero);
                    break;
                case MinionData unit:
                    _ui.Stage?.Inspect(null, unit.MinionID);
                    section.text = Tr ? "Birlik Profili" : "Unit Profile";
                    Vitals(unit.Stats);
                    UnitDetails(unit);
                    break;
                case TowerData tower:
                    _ui.Stage?.Inspect(null, tower.TowerID);
                    section.text = Tr ? "Kule planı" : "Tower blueprint";
                    TowerDetails(tower);
                    break;
            }
        }

        private void HeroDetails(CharacterClassData hero)
        {
            _details.Clear();
            _details.scrollOffset = Vector2.zero;
            var tabs = Box(_details, "row", "tabs");

            void Tab(string title, bool perks)
            {
                var button = new Button(() =>
                {
                    _perks = perks;
                    HeroDetails(hero);
                }) { text = title };
                button.EnableInClassList("selected", _perks == perks);
                tabs.Add(button);
            }

            Tab(Tr ? "Genel bakış" : "Overview", false);
            Tab(Tr ? "Geliştirmeler" : "Match perks", true);
            if(_perks)
            {
                for(int i = 0; i < (hero.PerkTiers?.Length ?? 0); i++)
                {
                    var tier = hero.PerkTiers[i];
                    if(tier == null) continue;
                    var heading = Box(_details, "row", "tier");
                    Text(heading, (Tr ? "Seviye " : "Level ") + (i + 2), "accent");
                    Text(heading, "+" + tier.XpCost + " XP", "gold");
                    var choices = Box(_details, "row", "choices");
                    Choice(choices, tier.Left);
                    Choice(choices, tier.Right);
                }
                return;
            }
            Text(_details, Tr ? hero.Description : hero.EnglishDescription, "copy");
            if(!string.IsNullOrEmpty(hero.Passive))
            {
                var passive = Box(_details, "passive");
                Text(passive, Tr ? "Pasif" : "Passive", "accent");
                Text(passive, Tr ? hero.Passive : hero.EnglishPassive, "copy");
            }
            MobileStats(hero.Stats);
        }

        private void Choice(VisualElement parent, Perk perk)
        {
            if(perk == null) return;
            var block = Box(parent, "choice");
            Text(block, Tr ? perk.Title : perk.EnglishTitle, "gold");
            Text(block, perk.Describe(Tr), "perk");
        }

        private void UnitDetails(MinionData unit)
        {
            Text(_details, Local(unit.DescriptionKey), "copy");
            Row(Tr ? "Maliyet" : "Cost", unit.Cost);
            Row(Tr ? "Menzil" : "Range", unit.AttackRange);
            Row(Tr ? "Hareket" : "Movement", unit.IsFlying ? (Tr ? "Uçan" : "Flying") : (Tr ? "Kara" : "Ground"));
            MobileStats(unit.Stats);
            if(unit.Type == MinionType.Healer)
            {
                Text(_details, Tr ? "İyileştirme" : "Healing", "subtitle");
                Row(Tr ? "Şifa" : "Health restored", unit.HealAmount);
                Row(Tr ? "Aralık" : "Interval", unit.HealCooldown + (Tr ? " sn" : " s"));
                Row(Tr ? "Yarıçap" : "Radius", unit.HealRadius);
            }
            else if(unit.AttackType == MinionAttackType.AoE)
            {
                Text(_details, Tr ? "Alan saldırısı" : "Area attack", "subtitle");
                Row(Tr ? "Saldırı açısı" : "Cone angle", unit.AoeConeAngle + "°");
                Row(Tr ? "Hasar aralığı" : "Damage interval", unit.AoeTickRate + (Tr ? " sn" : " s"));
            }
            Text(_details, Tr ? "Yenilgi ödülü" : "Defeat reward", "subtitle");
            Row(Tr ? "Altın ve XP" : "Gold and XP", unit.RewardGold + "  /  " + unit.RewardXP);
        }

        private void TowerDetails(TowerData tower)
        {
            Text(_details, Local(tower.DescriptionKey), "copy");
            var header = Box(_details, "row", "tier");
            Text(header, Tr ? "Seviye" : "Level", "metric");
            for(int i = 1; i <= tower.MaxLevel; i++) Text(header, i.ToString(), "number");

            void Compare(string title, System.Func<TowerLevelData, float> get)
            {
                var row = Box(_details, "row", "comparison");
                Text(row, title, "metric");
                for(int i = 1; i <= tower.MaxLevel; i++)
                {
                    var level    = tower.GetLevelData(i);
                    var label    = Text(row, level == null ? "–" : get(level).ToString("0.##"), "number");
                    var previous = tower.GetLevelData(i - 1);
                    if(i > 1 && level != null && previous != null && get(level) > get(previous))
                        label.AddToClassList("increase");
                }
            }

            Compare(Tr ? "Maliyet" : "Cost", l => l.Cost);
            Compare(Tr ? "Can" : "Health", l => l.Stats.MaxHealth);
            Compare(Tr ? "Hasar" : "Damage", l => l.Stats.BaseDamage);
            Compare(Tr ? "Zırh" : "Armor", l => l.Stats.BaseArmor);
            Compare(Tr ? "Menzil" : "Range", l => l.AttackRange);
            Compare(Tr ? "Saldırı hızı" : "Attack speed", l => l.Stats.BaseAttackSpeed);
            int total = tower.GetTotalCost(tower.MaxLevel);
            Text(_details, Tr ? "İnşa ve tüm yükseltmeler" : "Build and all upgrades", "subtitle");
            Row(Tr ? "Toplam maliyet" : "Total cost", total);
            for(int i = 1; i <= tower.MaxLevel; i++)
            {
                var level = tower.GetLevelData(i);
                if(level != null) Vital((Tr ? "Toplam " : "Total ") + new string('I', i), tower.GetTotalCost(i));
            }
        }

        private void MobileStats(BaseStats stats)
        {
            Text(_details, Tr ? "Temel değerler" : "Base attributes", "subtitle");
            Row(Tr ? "Saldırı hızı" : "Attack speed", stats.BaseAttackSpeed);
            Row(Tr ? "Hareket hızı" : "Move speed", stats.BaseMoveSpeed);
        }

        private void Vitals(BaseStats stats)
        {
            Vital(Tr ? "Can" : "Health", stats.MaxHealth);
            Vital(Tr ? "Hasar" : "Damage", stats.BaseDamage);
            Vital(Tr ? "Zırh" : "Armor", stats.BaseArmor);
        }

        private void Vital(string title, float value)
        {
            var group = Box(_root.Q("Vitals"), "vital");
            Text(group, title, "caption");
            Text(group, value.ToString("0.##"), "amount");
        }

        private void Row(string title, object value) => _details.Add(StatLine.Create(title, value));

        private static VisualElement Box(VisualElement parent, params string[] styles)
        {
            var element = new VisualElement();
            foreach(var style in styles) element.AddToClassList(style);
            parent.Add(element);
            return element;
        }

        private static Label Text(VisualElement parent, string value, string style)
        {
            var label = new Label(value);
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }
    }
}
