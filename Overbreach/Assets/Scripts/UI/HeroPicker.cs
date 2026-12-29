using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    internal sealed class HeroPicker
    {
        private readonly MenuStage     _stage;
        private readonly VisualElement _portraits;
        private readonly Label         _name;
        private readonly string[]      _names;
        private          int           _pointer = -1;
        private          float         _lastX;
        private          float         _distance;

        public HeroPicker(VisualElement root, MenuStage stage)
        {
            _stage                                 =  stage;
            _portraits                             =  root.Q("Portraits");
            _name                                  =  root.Q<Label>("HeroName");
            _names                                 =  new string[stage.Heroes.Count];
            root.Q<Button>("PreviousHero").clicked += () => stage.Select(stage.Index - 1);
            root.Q<Button>("NextHero").clicked     += () => stage.Select(stage.Index + 1);
            for(int i = 0; i < _names.Length; i++)
            {
                int index  = i;
                var hero   = stage.Heroes[i];
                var button = new Button(() => stage.Select(index)) { name = hero.key };
                button.style.backgroundImage = new StyleBackground(hero.portrait);
                button.AddToClassList("portrait");
                _portraits.Add(button);
                SetName(i, hero.key);
            }
            var drag = root.Q("TurnHero");
            drag.RegisterCallback<PointerDownEvent>(e =>
            {
                if(e.button != 0 || _pointer >= 0) return;
                _pointer  = e.pointerId;
                _lastX    = e.position.x;
                _distance = 0;
                drag.CapturePointer(_pointer);
            });
            drag.RegisterCallback<PointerMoveEvent>(e =>
            {
                if(e.pointerId != _pointer) return;
                float delta = e.position.x - _lastX;
                _lastX    =  e.position.x;
                _distance += Mathf.Abs(delta);
                if(_distance > 5) stage.Rotate(-delta * 240 / Mathf.Max(1, drag.contentRect.width));
            });
            drag.RegisterCallback<PointerUpEvent>(e =>
            {
                if(e.pointerId != _pointer) return;
                if(_distance <= 5) stage.Gesture();
                drag.ReleasePointer(_pointer);
                _pointer = -1;
            });
            drag.RegisterCallback<PointerCaptureOutEvent>(_ => _pointer = -1);
            var picker = root.Q("HeroPicker");
            root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                var   size  = e.newRect.size;
                float scale = Mathf.Min(size.x / 1280, size.y / 720);
                picker.style.scale = new Scale(new Vector3(scale, scale, 1));
                picker.style.left  = size.x * .70f - picker.resolvedStyle.width * .5f;
            });
            stage.Changed += Refresh;
        }

        public void SetName(int index, string text)
        {
            _names[index]             = text;
            _portraits[index].tooltip = text;
            if(index == _stage.Index) _name.text = text;
            _portraits[index].EnableInClassList("chosen", index == _stage.Index);
        }

        public void Refresh()
        {
            for(int i = 0; i < _names.Length; i++) SetName(i, _names[i]);
        }

        public void Dispose() => _stage.Changed -= Refresh;
    }
}
