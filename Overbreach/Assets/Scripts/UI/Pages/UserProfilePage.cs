using Character.Combat;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class UserProfilePage : UIPage
    {
        public override         UIPageType      PageType => UIPageType.UserProfile;
        private                 UserDataManager _user;
        private                 UIManager       _ui;
        private                 MainMenuPage    _menu;
        private                 VisualElement   _root;
        private                 float           _winShare;
        private                 bool            _hasMatches;
        private readonly static Color32         WinColor  = new(114, 215, 197, 255);
        private readonly static Color32         LossColor = new(229, 130, 106, 255);

        [Inject]
        public void Construct(UserDataManager user, UIManager ui)
        {
            _user = user;
            _ui   = ui;
        }

        private void Awake()
        {
            MenuLayout.Fit(uiDocument.rootVisualElement, "Board", 1280, 720);
            _root                                      =  uiDocument.rootVisualElement.Q("Root");
            _root.Q<Button>("Btn_Back").clicked        += () => _ui.GoBack();
            _root.Q("Shade").generateVisualContent     += DrawShade;
            _root.Q("Ring").generateVisualContent      += DrawRing;
            _root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            MenuLayout.BindRotation(_root.Q("Spin"), degrees => _ui.Stage?.Rotate(degrees));
            Hide();
        }

        protected override void Start()
        {
            _menu                    =  _ui.GetPage<MainMenuPage>(UIPageType.MainMenu);
            _menu.DisplayNameChanged += SetName;
            _user.OnDataLoaded       += DrawStats;
            base.Start();
        }

        public override void Show()
        {
            base.Show();
            SetName(_menu.DisplayName);
            DrawStats(_user.ProgressData);
        }

        private void SetName(string value)
        {
            var label = _root.Q<Label>("Nickname");
            label.text    = value;
            label.tooltip = value;
        }

        private static void DrawShade(MeshGenerationContext ctx)
        {
            var   size  = ctx.visualElement.contentRect.size;
            float scale = Mathf.Min(size.x / 1280, size.y / 720);
            float mid   = size.x / 2;
            Color32 Ink(byte alpha) => new(5, 13, 26, alpha);
            MenuLayout.Strip(ctx, 0, 0, mid, size.y, Ink(254), Ink(248), false);
            MenuLayout.Strip(ctx, mid, 0, mid + 245 * scale, size.y, Ink(248), Ink(0), false);
            MenuLayout.Strip(ctx, 0, size.y / 2 + 96 * scale, size.x, size.y / 2 + 265 * scale, Ink(0), Ink(246), true);
            MenuLayout.Strip(ctx, 0, size.y / 2 + 265 * scale, size.x, size.y, Ink(246), Ink(255), true);
        }

        private void DrawRing(MeshGenerationContext ctx)
        {
            var pen    = ctx.painter2D;
            var center = ctx.visualElement.contentRect.center;

            void Arc(float radius, float width, Color color, float start, float end)
            {
                pen.lineWidth   = width;
                pen.strokeColor = color;
                pen.BeginPath();
                pen.Arc(center, radius, Angle.Degrees(start), Angle.Degrees(end));
                pen.Stroke();
            }

            Arc(101, 1, new Color32(189, 155, 92, 210), 0, 360);
            Arc(86, 12, new Color32(42, 56, 74, 255), 0, 360);
            Arc(74, 1, new Color32(192, 165, 111, 128), 0, 360);
            if(!_hasMatches) return;
            float split = -90 + 360 * _winShare;
            float gap   = Mathf.Min(1.4f, Mathf.Min(_winShare, 1 - _winShare) * 80);
            if(_winShare > 0) Arc(86, 12, WinColor, -90 + gap, split - gap);
            if(_winShare < 1) Arc(86, 12, LossColor, split + gap, 270 - gap);
        }

        private void DrawStats(PlayerProgress stats) => RenderStats(stats, SkillReadout.Turkish);

        private void RenderStats(PlayerProgress stats, bool tr)
        {
            var culture = System.Globalization.CultureInfo.GetCultureInfo(tr ? "tr-TR" : "en-US");
            int matches = stats?.Matches ?? 0;
            _hasMatches = matches > 0;
            _winShare   = _hasMatches ? (float)stats.Wins / matches : 0;
            _root.Q("Ring").MarkDirtyRepaint();
            void Set(string name, string text) => _root.Q<Label>(name).text = text;
            Set("Rate", _hasMatches ? _winShare.ToString("P1", culture).Replace(" ", "") : "—");
            Set("RateLabel", tr ? "Kazanma oranı" : "Win rate");
            Set("MatchesLabel", tr ? "Toplam maç" : "Matches");
            Set("WinsLabel", tr ? "Galibiyet" : "Wins");
            Set("LossesLabel", tr ? "Mağlubiyet" : "Losses");
            Set("Matches", stats?.Matches.ToString("N0", culture) ?? "—");
            Set("Wins", stats?.Wins.ToString("N0", culture) ?? "—");
            Set("Losses", stats?.Losses.ToString("N0", culture) ?? "—");
            Set("Combat", tr ? "Savaş istatistikleri" : "Combat stats");
            Set("Hint", tr ? "Döndürmek için sürükle" : "Drag to rotate");
            Set("Notice", stats == null ? (tr ? "İstatistikler henüz yüklenmedi." : "Stats have not loaded yet.") :
                !_hasMatches            ? (tr ? "Henüz tamamlanmış maç yok." : "No completed matches yet.") : "");

            var rows = _root.Q("CombatRows");
            rows.Clear();

            void Row(string icon, string name, string total, string average)
            {
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList(icon == null ? "columns" : "combat-row");
                var image = new VisualElement();
                image.AddToClassList("symbol");
                if(icon != null) image.AddToClassList(icon);
                row.Add(image);
                row.Add(new Label(name));
                var sum = new Label(total);
                sum.AddToClassList("sum");
                row.Add(sum);
                var mean = new Label(average);
                mean.AddToClassList("mean");
                row.Add(mean);
                rows.Add(row);
            }

            void Metric(string icon, string title, int? value) =>
                Row(icon, title, value?.ToString("N0", culture) ?? "—",
                    _hasMatches ? (value.Value / (double)matches).ToString("N2", culture) : "—");

            Row(null, "", tr ? "Toplam" : "Total", tr ? "Maç başına" : "Per match");
            Metric("kills", tr ? "Öldürme" : "Kills", stats?.Kills);
            Metric("deaths", tr ? "Ölüm" : "Deaths", stats?.Deaths);
            Metric("assists", tr ? "Asist" : "Assists", stats?.Assists);
        }

        protected override async UniTask TranslateUIAsync()
        {
            _root.Q<Label>("Lbl_Profile").text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Profile");
            _root.Q<Label>("BackText").text    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");
            DrawStats(_user.ProgressData);
        }

        protected override void OnDestroy()
        {
            if(_menu) _menu.DisplayNameChanged -= SetName;
            if(_user) _user.OnDataLoaded       -= DrawStats;
            base.OnDestroy();
        }
    }

    internal static class StatLine
    {
        public static VisualElement Create(string caption, object value)
        {
            var row = new VisualElement();
            row.AddToClassList("stat-line");
            row.Add(new Label(caption));
            var label = new Label(value.ToString());
            label.AddToClassList("stat-value");
            row.Add(label);
            return row;
        }
    }
}
