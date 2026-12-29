using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    // Layout belongs to the visual tree so a UIDocument also renders in Edit Mode.
    [UxmlElement]
    public partial class SunsetScreen : VisualElement
    {
        private VisualElement _board;
        private VisualElement _rail;
        private VisualElement _picker;

        public SunsetScreen()
        {
            RegisterCallback<GeometryChangedEvent>(LayoutScreen);
        }

        private void LayoutScreen(GeometryChangedEvent evt)
        {
            var size = evt.newRect.size;
            if(size.x <= 0 || size.y <= 0) return;
            if(_board == null && _rail == null) BindArtwork();

            float scale = Mathf.Min(size.x / 1280, size.y / 720);
            var   fit   = new Scale(new Vector3(scale, scale, 1));
            if(_board != null)
            {
                _board.style.scale = fit;
                return;
            }
            if(_rail == null || _picker == null) return;
            _rail.style.scale   = fit;
            _rail.style.height  = size.y / scale;
            _picker.style.scale = fit;
            _picker.style.left  = size.x * .70f - _picker.resolvedStyle.width * .5f;
        }

        private void BindArtwork()
        {
            _board = this.Q("Board");
            if(_board != null)
            {
                this.Q("Shade").generateVisualContent += DrawGate;
                this.Q<Label>("Version").text         =  "v" + Application.version;
                this.Query<Button>(className: "enter").ForEach(button =>
                    button.generateVisualContent += MenuLayout.DrawPlate);
                return;
            }

            _rail = this.Q(className: "sunset-nav");
            if(_rail == null) return;
            _picker                                     =  this.Q("HeroPicker");
            this.Q("SunsetShade").generateVisualContent += DrawCourt;
            this.Q("GoldPlate").generateVisualContent   += MenuLayout.DrawPlate;
            this.Q<Label>("Lbl_Version").text           =  "v" + Application.version;
#if UNITY_EDITOR
            if(!Application.isPlaying)
            {
                var stage     = Object.FindFirstObjectByType<MenuStage>();
                var portraits = this.Q("Portraits");
                if(stage == null || stage.Heroes == null) return;
                foreach(var hero in stage.Heroes)
                {
                    var icon = new Button { pickingMode = PickingMode.Ignore };
                    icon.style.backgroundImage = new StyleBackground(hero.portrait);
                    icon.AddToClassList("portrait");
                    portraits.Add(icon);
                    if(!hero.model || !hero.model.gameObject.activeInHierarchy) continue;
                    icon.AddToClassList("chosen");
                    this.Q<Label>("HeroName").text = hero.key;
                }
            }
#endif
        }

        private static void DrawGate(MeshGenerationContext ctx)
        {
            var   size  = ctx.visualElement.contentRect.size;
            float scale = Mathf.Min(size.x / 1280, size.y / 720);
            float edge  = size.x * .5f - 210 * scale;
            Color32 Ink(byte alpha) => new(6, 14, 28, alpha);
            MenuLayout.Strip(ctx, 0, 0, edge, size.y, Ink(253), Ink(231), false);
            MenuLayout.Strip(ctx, edge, 0, edge + 310 * scale, size.y, Ink(231), Ink(0), false);
            MenuLayout.Strip(ctx, 0, size.y * .67f, size.x, size.y, Ink(0), Ink(193), true);
            MenuLayout.Strip(ctx, 0, 0, size.x, size.y * .24f, Ink(96), Ink(0), true);
        }

        // Vertex tints keep the live camera visible without a full-screen texture.
        private static void DrawCourt(MeshGenerationContext context)
        {
            var   rect = context.visualElement.contentRect;
            float w    = rect.width, h = rect.height;
            Color32 Ink(byte alpha) => new Color32(7, 14, 26, alpha);
            MenuLayout.Strip(context, 0, 0, w * .20f, h, Ink(254), Ink(232), false);
            MenuLayout.Strip(context, w * .20f, 0, w * .51f, h, Ink(232), Ink(0), false);
            MenuLayout.Strip(context, w * .86f, 0, w, h, Ink(0), Ink(132), false);
            MenuLayout.Strip(context, 0, h * .57f, w, h * .86f, Ink(0), Ink(179), true);
            MenuLayout.Strip(context, 0, h * .86f, w, h, Ink(179), Ink(252), true);
        }
    }
}
