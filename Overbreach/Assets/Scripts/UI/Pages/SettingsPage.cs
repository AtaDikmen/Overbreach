using System;
using System.Collections.Generic;
using Audio;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class SettingsPage : UIPage
    {
        public override UIPageType PageType    => UIPageType.Settings;
        public          bool       IsOpen      { get; private set; }
        public          bool       IsRebinding => _keyboard.IsRebinding;
        public event   Action      Closed;
        internal event Action      LeaveConfirmed;
        private bool               _confirmingLeave;

        internal void ConfigureLeave(bool available, bool practice, bool resumable)
        {
            bool tr    = Character.Combat.SkillReadout.Turkish;
            var  leave = _root.Q<Button>("LeaveMatch");
            leave.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            leave.text          = practice ? (tr ? "Antrenmanı Bitir" : "End Practice") : (tr ? "Maçtan Ayrıl" : "Leave Match");
            _root.Q<Label>("LeaveTitle").text = practice
                ? (tr ? "Antrenman bitsin mi?" : "End practice?")
                : (tr ? "Maçtan ayrılmak istiyor musun?" : "Leave this match?");
            _root.Q<Label>("LeaveBody").text = practice
                ? (tr ? "Antrenman sona erecek ve ana menüye döneceksin." : "Practice will end and you will return to the main menu.")
                : resumable
                    ? (tr ? "Karakterini bir bot devralacak. Oyun açıkken maç devam ediyorsa ana menüden geri dönebilirsin."
                        : "A bot will take over your hero. Keep the game open to rejoin from the main menu while the match is active.")
                    : (tr ? "Ana menüye döneceksin. Bu maça geri dönemeyebilirsin." : "You will return to the main menu. You may not be able to rejoin this match.");
            _root.Q<Button>("Stay").text         = tr ? "Vazgeç" : "Cancel";
            _root.Q<Button>("ConfirmLeave").text = leave.text;
        }

        private void ToggleLeave(bool open)
        {
            _confirmingLeave = open;
            _root.Q(className: "sidebar").SetEnabled(!open);
            _root.Q(className: "panel").SetEnabled(!open);
            _root.Q("LeaveOverlay").style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if(IsOpen) _root.Q<Button>(open ? "Stay" : "LeaveMatch").Focus();
        }

        internal bool CancelLeave()
        {
            if(!_confirmingLeave) return false;
            ToggleLeave(false);
            return true;
        }

        private          UIManager                    _uiManager;
        private          UserDataManager              _userDataManager;
        private          AudioPoolManager             _audioManager;
        private          VisualElement                _root;
        private          KeyboardSettings             _keyboard;
        private readonly Dictionary<string, string>   _text       = new();
        private readonly List<Action<PlayerSettings>> _loadVolume = new();
        private readonly string[]                     _tabs       = { "Audio", "Video", "Controls" };
        private          string                       _tab        = "Audio";
        private          bool                         _audioDirty;
        private          VideoSettings                _video;
        private          VideoSettings                _saved;
        private          List<Vector2Int>             _sizes;

        [Inject]
        public void Construct(AudioPoolManager audioManager, UIManager uiManager, UserDataManager userDataManager)
        {
            _audioManager    = audioManager;
            _uiManager       = uiManager;
            _userDataManager = userDataManager;
        }

        private void Awake()
        {
            _root = uiDocument.rootVisualElement.Q("Root");
            MenuLayout.Fit(uiDocument.rootVisualElement, "Board", 1280, 720);
            _root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            _root.Q("Shade").generateVisualContent     += DrawShade;
            foreach(string tab in _tabs)
                _root.Q<Button>("Tab_" + tab).clicked += () => SelectTab(tab);
            _root.Q<Button>("LeaveMatch").clicked += () =>
            {
                if(!IsRebinding && LeaveConfirmed != null) ToggleLeave(true);
            };
            _root.Q<Button>("Stay").clicked += () => CancelLeave();
            _root.Q<Button>("ConfirmLeave").clicked += () =>
            {
                if(!_confirmingLeave || !IsOpen) return;
                ToggleLeave(false);
                LeaveConfirmed?.Invoke();
            };
            _root.Q<Button>("Btn_Back").clicked += () => _uiManager.GoBack();
            _root.Q<Button>("Reset").clicked    += ResetTab;
            _root.Q<Button>("Apply").clicked += () =>
            {
                _video.Save();
                _saved = _video;
                RefreshVideo();
                Hint("Applied");
            };

            BindVolume("MasterVol", s => s.MasterVol, (s,       v) => s.MasterVol    = v);
            BindVolume("MusicVol", s => s.MusicVol, (s,         v) => s.MusicVol     = v);
            BindVolume("SFXVol", s => s.SFXVol, (s,             v) => s.SFXVol       = v);
            BindVolume("UIVol", s => s.UIVol, (s,               v) => s.UIVol        = v);
            BindVolume("AmbienceVol", s => s.AmbienceVol, (s,   v) => s.AmbienceVol  = v);
            BindVolume("NarratorVol", s => s.NarratorVol, (s,   v) => s.NarratorVol  = v);
            BindVolume("VoiceChatVol", s => s.VoiceChatVol, (s, v) => s.VoiceChatVol = v);
            BindChoice("Mode", _ => _video.Windowed       = !_video.Windowed);
            BindChoice("Resolution", d => _video.Size     = Cycle(_sizes, _video.Size, d));
            BindSwitch("VSync", on => _video.VSync        = on);
            BindChoice("FrameRate", d => _video.FrameRate = Cycle(new[] { -1, 30, 60, 75, 90, 120, 144, 165, 240 }, _video.FrameRate, d));
            BindSwitch("Shadows", on => _video.Shadows    = on);
            _keyboard = new KeyboardSettings(_root, Hint);
            base.Hide();
        }

        private static void DrawShade(MeshGenerationContext ctx)
        {
            var   size  = ctx.visualElement.contentRect.size;
            float scale = Mathf.Min(size.x / 1280, size.y / 720);
            float edge  = size.x / 2 - 240 * scale;
            Color32 Ink(byte alpha) => new(6, 14, 27, alpha);
            MenuLayout.Strip(ctx, 0, 0, edge, size.y, Ink(95), Ink(45), false);
            MenuLayout.Strip(ctx, edge, 0, size.x, size.y, Ink(245), Ink(255), false);
            MenuLayout.Strip(ctx, 0, 0, edge, size.y / 2 - 98 * scale, Ink(233), Ink(0), true);
            MenuLayout.Strip(ctx, 0, size.y / 2, edge, size.y, Ink(0), Ink(247), true);
        }

        public override void Show()
        {
            base.Show();
            IsOpen = true;
            _sizes = VideoSettings.GetSizes();
            _saved = _video = VideoSettings.Load();
            SelectTab(_tab);
            LoadAudio().Forget();
        }

        public override void Hide()
        {
            base.Hide();
            if(!IsOpen) return;
            IsOpen = false;
            CancelLeave();
            _keyboard.Cancel();
            if(_audioDirty) _userDataManager?.SaveSettings();
            _audioDirty = false;
            PlayerPrefs.Save();
            Closed?.Invoke();
        }

        private void SelectTab(string selected)
        {
            _keyboard.Cancel();
            _tab = selected;
            foreach(string tab in _tabs)
            {
                bool active = tab == selected;
                _root.Q<Button>("Tab_" + tab).EnableInClassList("current", active);
                _root.Q(tab + "Panel").style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            _root.Q<Label>("Section").text = _root.Q<Label>(selected).text;
            _root.Q("Apply").style.display = selected == "Video" ? DisplayStyle.Flex : DisplayStyle.None;
            _root.Q("Reset").SetEnabled(selected != "Audio" || _root.Q("AudioPanel").enabledSelf);
            if(selected == "Video") RefreshVideo();
            else Hint(selected == "Audio" ? "Auto" : "Rebind");
        }

        private void ResetTab()
        {
            if(_tab == "Video")
            {
                _video = VideoSettings.Defaults;
                RefreshVideo();
            }
            else if(_tab == "Controls") _keyboard.Reset();
            else
            {
                foreach(var slider in _root.Q("AudioPanel").Query<Slider>().ToList()) slider.value = 0.5f;
            }
        }

        private async UniTask LoadAudio()
        {
            if(_userDataManager != null && !_userDataManager.IsDataLoaded)
            {
                _root.Q("AudioPanel").SetEnabled(false);
                if(_tab == "Audio") _root.Q("Reset").SetEnabled(false);
                await _userDataManager.InitializeAsync();
            }
            if(!this || !IsOpen) return;
            _root.Q("AudioPanel").SetEnabled(true);
            if(_tab == "Audio") _root.Q("Reset").SetEnabled(true);
            foreach(var load in _loadVolume) load(_userDataManager?.SettingsData);
        }

        private void BindVolume(string key, Func<PlayerSettings, float> read, Action<PlayerSettings, float> write)
        {
            var slider  = _root.Q<Slider>("Sld_" + key);
            var percent = _root.Q<Label>(key.Substring(0, key.Length - 3) + "Percent");
            var fill    = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("fill");
            slider.Q(className: "unity-base-slider__tracker").Add(fill);

            void Display(float value)
            {
                percent.text     = Mathf.RoundToInt(value * 100) + "%";
                fill.style.width = Length.Percent(value * 100);
                _audioManager?.SetGroupVolume(key, value);
            }

            _loadVolume.Add(settings =>
            {
                float value = settings != null ? read(settings) : PlayerPrefs.GetFloat(key, 1f);
                slider.SetValueWithoutNotify(value);
                Display(value);
            });
            slider.RegisterValueChangedCallback(evt =>
            {
                Display(evt.newValue);
                PlayerPrefs.SetFloat(key, evt.newValue);
                if(_userDataManager?.SettingsData == null) return;
                write(_userDataManager.SettingsData, evt.newValue);
                _audioDirty = true;
            });
        }

        private static T Cycle<T>(IList<T> choices, T value, int direction)
        {
            return choices[(choices.IndexOf(value) + direction + choices.Count) % choices.Count];
        }

        private void BindChoice(string name, Action<int> change)
        {
            _root.Q<Button>(name + "Prev").clicked += () =>
            {
                change(-1);
                RefreshVideo();
            };
            _root.Q<Button>(name + "Next").clicked += () =>
            {
                change(1);
                RefreshVideo();
            };
        }

        private void BindSwitch(string key, Action<bool> set)
        {
            _root.Q<Button>(key + "On").clicked += () =>
            {
                set(true);
                RefreshVideo();
            };
            _root.Q<Button>(key + "Off").clicked += () =>
            {
                set(false);
                RefreshVideo();
            };
        }

        private void ShowSwitch(string key, bool enabled)
        {
            var on  = _root.Q<Button>(key + "On");
            var off = _root.Q<Button>(key + "Off");
            on.text  = Text("On");
            off.text = Text("Off");
            on.EnableInClassList("chosen", enabled);
            off.EnableInClassList("chosen", !enabled);
        }

        private void RefreshVideo()
        {
            void Set(string name, string value) => _root.Q<Label>(name + "Value").text = value;
            Set("Mode", Text(_video.Windowed ? "Windowed" : "Borderless"));
            Set("Resolution", $"{_video.Size.x} × {_video.Size.y}");
            ShowSwitch("VSync", _video.VSync);
            Set("FrameRate", _video.VSync ? Text("Synced") : _video.FrameRate < 0 ? Text("Unlimited") : _video.FrameRate + " FPS");
            ShowSwitch("Shadows", _video.Shadows);
            _root.Q("FrameRateRow").SetEnabled(!_video.VSync);
            _root.Q("ResolutionRow").SetEnabled(_sizes.Count > 1);
            bool dirty = !_video.Equals(_saved);
            _root.Q("Apply").SetEnabled(dirty);
            Hint(dirty ? "Pending" : "Applied");
        }

        private string Text(string key) => _text.TryGetValue(key, out var text) ? text : key;
        private void   Hint(string key) => _root.Q<Label>("Hint").text = Text(key);

        protected override async UniTask TranslateUIAsync()
        {
            var menu = LocalizationTable.Menu;
            _root.Q<Label>("Txt_Settings").text = await LocalizationService.GetLocalizedStringAsync(menu, "Settings");
            _root.Q<Label>("BackText").text     = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");
            foreach(string key in new[]
                                  {
                                      "Audio", "Controls", "Reset", "Vol_Master", "Vol_Music", "Vol_SFX",
                                      "Vol_UI", "Vol_Ambience", "Vol_Narrator", "Vol_VoiceChat"
                                  })
                _root.Q<TextElement>(key).text = await LocalizationService.GetLocalizedStringAsync(menu, key);

            foreach(string key in new[]
                                  {
                                      "Video", "Mode", "Resolution", "Windowed", "Borderless", "VSync",
                                      "FrameRate", "Shadows", "On", "Off", "Unlimited", "Apply", "Applied",
                                      "Pending", "Auto", "Up", "Down", "Left", "Right",
                                      "Jump", "Interact", "MobilitySkill", "Ultimate", "Rebind", "Waiting",
                                      "Conflict", "Synced",
                                  })
            {
                _text[key] = await LocalizationService.GetLocalizedStringAsync(menu, "Settings_" + key);
                var label                    = _root.Q<TextElement>(key);
                if(label != null) label.text = _text[key];
            }
            bool tr = Character.Combat.SkillReadout.Turkish;
            _root.Q<Label>("Movement").text = tr ? "Hareket" : "Movement";
            _root.Q<Label>("Actions").text  = tr ? "Eylemler" : "Actions";
            _root.Q<Label>("Recall").text   = tr ? "Üsse dön" : "Recall to base";
            if(IsOpen && !IsRebinding) SelectTab(_tab);
        }

        protected override void OnDestroy()
        {
            _keyboard?.Dispose();
            base.OnDestroy();
        }
    }
}
