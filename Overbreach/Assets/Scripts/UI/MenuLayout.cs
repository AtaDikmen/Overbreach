using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    internal static class MenuLayout
    {
        internal static void BindDialog(VisualElement document, System.Func<bool> cancel)
        {
            Fit(document, "ModalContainer", 1280, 720);
            document.Q("Wash").generateVisualContent += ctx =>
            {
                var size = ctx.visualElement.contentRect.size;
                Strip(ctx, 0, 0, size.x, size.y * .65f, new Color32(93, 62, 42, 138), new Color32(11, 22, 39, 0), true);
                Strip(ctx, 0, 0, size.x, 2, new Color32(255, 220, 150, 255), new Color32(172, 124, 65, 255), true);
            };
            document.RegisterCallback<NavigationCancelEvent>(evt =>
            {
                if(cancel()) evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            document.RegisterCallback<KeyDownEvent>(evt =>
            {
                if(evt.keyCode == KeyCode.Escape && cancel()) evt.StopPropagation();
            }, TrickleDown.TrickleDown);
        }

        internal static void DrawPlate(MeshGenerationContext context)
        {
            var rect = context.visualElement.contentRect;
            Strip(context, 0, 0, rect.width, rect.height,
                new Color32(255, 225, 152, 255), new Color32(219, 150, 64, 255), true, 16);
        }

        internal static void Strip(MeshGenerationContext context, float   x,   float y,        float right, float bottom,
            Color32                                      start,   Color32 end, bool  vertical, float point = 0)
        {
            bool pointed = point > 0;
            var  mesh    = context.Allocate(pointed ? 6 : 4, pointed ? 12 : 6);

            void Add(float px, float py, Color32 tint) => mesh.SetNextVertex(new Vertex
                                                                             {
                                                                                 position = new Vector3(px, py, Vertex.nearZ), tint = tint
                                                                             });

            Add(x + point, y, start);
            Add(right - point, y, vertical ? start : end);
            Add(right - point, bottom, end);
            Add(x + point, bottom, vertical ? end : start);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(1);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(3);
            if(!pointed) return;
            var mid = Color32.Lerp(start, end, .5f);
            Add(x, (y + bottom) * .5f, mid);
            Add(right, (y + bottom) * .5f, mid);
            mesh.SetNextIndex(4);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(3);
            mesh.SetNextIndex(1);
            mesh.SetNextIndex(5);
            mesh.SetNextIndex(2);
        }

        internal static void DrawCurtain(MeshGenerationContext ctx, bool guide = false)
        {
            var   size   = ctx.visualElement.contentRect.size;
            float w      = size.x, h = size.y;
            float half   = Mathf.Min(w / 1280, h / 720) * 240;
            float center = w / 2 - (guide ? half * .125f : 0);
            float left   = center - half, right = center + half;
            Color32 Ink(byte opacity) => new Color32(6, 14, 26, opacity);
            Strip(ctx, 0, 0, left, h, Ink(251), Ink(242), false);
            Strip(ctx, left, 0, left + half * .55f, h, Ink(242), Ink(0), false);
            Strip(ctx, right - half * .55f, 0, right, h, Ink(0), Ink(242), false);
            Strip(ctx, right, 0, w, h, Ink(242), Ink(251), false);
            float scale   = half / 240;
            float fadeEnd = h / 2 + (guide ? 220 : 140) * scale;
            Strip(ctx, 0, 0, w, h / 2 - 165 * scale, Ink(246), Ink(0), true);
            Strip(ctx, 0, h / 2, w, fadeEnd, Ink(0), Ink(244), true);
            Strip(ctx, 0, fadeEnd, w, h, Ink(244), Ink(255), true);
        }

        internal static void BindRotation(VisualElement area, System.Action<float> rotate)
        {
            int   pointer = -1;
            float lastX   = 0;
            area.RegisterCallback<PointerDownEvent>(evt =>
            {
                if(evt.target != area || evt.button != 0 || pointer >= 0) return;
                pointer = evt.pointerId;
                lastX   = evt.position.x;
                area.CapturePointer(pointer);
            });
            area.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if(pointer != evt.pointerId) return;
                rotate((lastX - evt.position.x) * 300 / Mathf.Max(1, area.worldBound.width));
                lastX = evt.position.x;
            });
            area.RegisterCallback<PointerUpEvent>(evt =>
            {
                if(pointer == evt.pointerId) area.ReleasePointer(pointer);
            });
            area.RegisterCallback<PointerCaptureOutEvent>(_ => pointer = -1);
        }

        public static void Fit(VisualElement document, string panelName, float width, float height)
        {
            var panel = document.Q(panelName);
            document.Q("Root").RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if(size.x <= 0 || size.y <= 0) return;
                float scale = Mathf.Min(size.x / width, size.y / height);
                panel.style.scale = new Scale(new Vector3(scale, scale, 1));
            });
        }
    }
}
