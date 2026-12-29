using System;
using Inputs;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace UI.Pages
{
    internal sealed class KeyboardSettings : IDisposable
    {
        private readonly InputActions                                      _actions = new();
        private readonly Action<string>                                    _hint;
        private readonly VisualElement                                     _root;
        private          InputActionRebindingExtensions.RebindingOperation _operation;
        private          int                                               _cancelFrame = -1;
        public           bool                                              IsRebinding => _operation != null || _cancelFrame == Time.frameCount;

        public KeyboardSettings(VisualElement root, Action<string> hint)
        {
            _root = root;
            _hint = hint;
            InputManager.LoadBindings(_actions);
            var player = _actions.Player;
            Bind("Up", player.Move, 1);
            Bind("Down", player.Move, 2);
            Bind("Left", player.Move, 3);
            Bind("Right", player.Move, 4);
            Bind("Jump", player.Jump);
            Bind("Interact", player.Interact);
            Bind("MobilitySkill", player.MobilitySkill);
            Bind("Ultimate", player.Ultimate);
            Bind("Recall", player.Recall);
        }

        private void Bind(string name, InputAction action, int index = 0)
        {
            var button = _root.Q<Button>("Key_" + name);
            void Refresh() => button.text = action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            Refresh();
            button.userData = (Action)Refresh;
            button.clicked += () =>
            {
                Cancel();
                _hint("Waiting");
                button.AddToClassList("waiting");
                button.text = "...";
                bool conflict = false;
                _operation = action.PerformInteractiveRebinding(index)
                                   .WithControlsHavingToMatchPath("<Keyboard>/*")
                                   .WithCancelingThrough("<Keyboard>/escape")
                                   .WithTimeout(10)
                                   .OnApplyBinding((operation, path) =>
                                   {
                                       foreach(var other in _actions.Player.Get().actions)
                                       {
                                           foreach(var binding in other.bindings)
                                           {
                                               if(binding.id == action.bindings[index].id ||
                                                  !string.Equals(binding.effectivePath, path, StringComparison.OrdinalIgnoreCase)) continue;
                                               conflict = true;
                                               return;
                                           }
                                       }
                                       action.ApplyBindingOverride(index, path);
                                       PlayerPrefs.SetString(InputManager.BindingsKey, _actions.asset.SaveBindingOverridesAsJson());
                                   })
                                   .OnCancel(op =>
                                   {
                                       _cancelFrame = Time.frameCount;
                                       Finish();
                                   })
                                   .OnComplete(op => Finish())
                                   .Start();

                void Finish()
                {
                    _operation.Dispose();
                    _operation = null;
                    button.RemoveFromClassList("waiting");
                    Refresh();
                    _hint(conflict ? "Conflict" : "Rebind");
                }
            };
        }

        public void Cancel() => _operation?.Cancel();

        public void Reset()
        {
            Cancel();
            _actions.asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(InputManager.BindingsKey);
            foreach(var button in _root.Q("ControlsPanel").Query<Button>().ToList())
                ((Action)button.userData).Invoke();
            _hint("Rebind");
        }

        public void Dispose()
        {
            Cancel();
            _actions.Dispose();
        }
    }
}
