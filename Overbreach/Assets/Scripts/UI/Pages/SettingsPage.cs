using Audio;
using Cysharp.Threading.Tasks;
using Enums;
using Core.Managers;
using PrimeTween;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class SettingsPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Settings;

        private AudioPoolManager _audioManager;
        private UIManager        _uiManager;
        private UserDataManager  _userDataManager;

        private Label _lblSettings;

        private Button _btnBack;
        private Button _btnReset;

        private Button _btnTabAudio;
        private Button _btnTabGraphics;
        private Button _btnTabControls;

        private VisualElement _imgAudioSelected;
        private VisualElement _imgGraphicsSelected;
        private VisualElement _imgControlsSelected;

        private VisualElement _conAudio;
        private VisualElement _conGraphics;
        private VisualElement _conControls;

        private VisualElement _currentActiveContainer;
        private VisualElement _currentActiveIndicator;

        private Slider _sldMaster;
        private Slider _sldSFX;
        private Slider _sldUI;
        private Slider _sldMusic;
        private Slider _sldAmbience;
        private Slider _sldVoiceChat;
        private Slider _sldNarrator;

        [Inject]
        public void Construct(AudioPoolManager audioManager, UIManager uiManager, UserDataManager userDataManager)
        {
            _audioManager    = audioManager;
            _uiManager       = uiManager;
            _userDataManager = userDataManager;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _lblSettings = root.Q<Label>("Txt_Settings");

            _btnBack  = root.Q<Button>("Btn_Back");
            _btnReset = root.Q<Button>("Btn_SetToDefault");

            _btnTabAudio    = root.Q<Button>("Btn_TabAudio");
            _btnTabGraphics = root.Q<Button>("Btn_TabGraphics");
            _btnTabControls = root.Q<Button>("Btn_TabControls");

            _imgAudioSelected    = root.Q<VisualElement>("Tab_Audio")?.Q<VisualElement>("Img_Selected");
            _imgGraphicsSelected = root.Q<VisualElement>("Tab_Graphics")?.Q<VisualElement>("Img_Selected");
            _imgControlsSelected = root.Q<VisualElement>("Tab_Controls")?.Q<VisualElement>("Img_Selected");

            _conAudio    = root.Q<VisualElement>("Con_AudioSettings");
            _conGraphics = root.Q<VisualElement>("Con_GraphicsSettings");
            _conControls = root.Q<VisualElement>("Con_ControlsSettings");

            _sldMaster    = root.Q<Slider>("Sld_MasterVol");
            _sldSFX       = root.Q<Slider>("Sld_SFXVol");
            _sldUI        = root.Q<Slider>("Sld_UIVol");
            _sldMusic     = root.Q<Slider>("Sld_MusicVol");
            _sldAmbience  = root.Q<Slider>("Sld_AmbienceVol");
            _sldVoiceChat = root.Q<Slider>("Sld_VoiceChatVol");
            _sldNarrator  = root.Q<Slider>("Sld_NarratorVol");

            RegisterCallbacks();

            // --- BAŞLANGIÇ DURUMU (DEFAULT STATE) ---
            if(_imgAudioSelected != null) _imgAudioSelected.style.display       = DisplayStyle.None;
            if(_imgGraphicsSelected != null) _imgGraphicsSelected.style.display = DisplayStyle.None;
            if(_imgControlsSelected != null) _imgControlsSelected.style.display = DisplayStyle.None;

            _currentActiveContainer = _conAudio;
            _currentActiveIndicator = _imgAudioSelected;

            if(_currentActiveIndicator != null) _currentActiveIndicator.style.display = DisplayStyle.Flex;

            if(_conGraphics != null) _conGraphics.style.display = DisplayStyle.None;
            if(_conControls != null) _conControls.style.display = DisplayStyle.None;

            base.Hide();
        }

        protected override async UniTask TranslateUIAsync()
        {
            _lblSettings.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Settings");

            _btnBack.text  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");
            _btnReset.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Reset");

            _btnTabAudio.text    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Audio");
            _btnTabGraphics.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Graphics");
            _btnTabControls.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Controls");

            _sldMaster.label    = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_Master");
            _sldSFX.label       = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_SFX");
            _sldUI.label        = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_UI");
            _sldMusic.label     = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_Music");
            _sldAmbience.label  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_Ambience");
            _sldNarrator.label  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_Narrator");
            _sldVoiceChat.label = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Vol_VoiceChat");
        }

        private void RegisterCallbacks()
        {
            if(_btnBack != null) _btnBack.clicked += OnBackClicked;

            if(_btnTabAudio != null) _btnTabAudio.clicked       += () => SwitchTab(_conAudio, _imgAudioSelected);
            if(_btnTabGraphics != null) _btnTabGraphics.clicked += () => SwitchTab(_conGraphics, _imgGraphicsSelected);
            if(_btnTabControls != null) _btnTabControls.clicked += () => SwitchTab(_conControls, _imgControlsSelected);
            if(_btnReset != null) _btnReset.clicked             += SetToReset;

            RegisterSlider(_sldMaster, "MasterVol");
            RegisterSlider(_sldSFX, "SFXVol");
            RegisterSlider(_sldUI, "UIVol");
            RegisterSlider(_sldMusic, "MusicVol");
            RegisterSlider(_sldAmbience, "AmbienceVol");
            RegisterSlider(_sldVoiceChat, "VoiceChatVol");
            RegisterSlider(_sldNarrator, "NarratorVol");
        }

        private void RegisterSlider(Slider slider, string prefKey)
        {
            if(slider == null) return;

            slider.RegisterValueChangedCallback(evt =>
            {
                float val = evt.newValue;

                //RAM'deki datayı güncelle (PlayFab'e yazmaz)
                UpdateLocalSettingsData(prefKey, val);
                _audioManager?.SetGroupVolume(prefKey, val);
            });
        }

        private void UpdateLocalSettingsData(string key, float value)
        {
            if(_userDataManager == null || !_userDataManager.IsDataLoaded) return;

            var settings = _userDataManager.SettingsData;

            switch(key)
            {
                case "MasterVol":
                    settings.MasterVol = value;
                    break;
                case "SFXVol":
                    settings.SFXVol = value;
                    break;
                case "UIVol":
                    settings.UIVol = value;
                    break;
                case "MusicVol":
                    settings.MusicVol = value;
                    break;
                case "AmbienceVol":
                    settings.AmbienceVol = value;
                    break;
                case "VoiceChatVol":
                    settings.VoiceChatVol = value;
                    break;
                case "NarratorVol":
                    settings.NarratorVol = value;
                    break;
            }
        }

        private void OnBackClicked()
        {
            _userDataManager?.SaveSettings();
            _uiManager.GoBack();
        }

        private void SwitchTab(VisualElement targetContainer, VisualElement targetIndicator)
        {
            if(targetContainer == null || _currentActiveContainer == targetContainer) return;

            if(_currentActiveIndicator != null)
                _currentActiveIndicator.style.display = DisplayStyle.None;

            _currentActiveIndicator = targetIndicator;

            if(_currentActiveIndicator != null)
                _currentActiveIndicator.style.display = DisplayStyle.Flex;

            var previousContainer = _currentActiveContainer;
            _currentActiveContainer = targetContainer;

            Tween.Custom(1f, 0f, duration: 0.15f, onValueChange: val => { previousContainer.style.opacity = val; }).OnComplete(() =>
            {
                previousContainer.style.display = DisplayStyle.None;

                targetContainer.style.display = DisplayStyle.Flex;
                Tween.Custom(0f, 1f, duration: 0.15f, onValueChange: val => { targetContainer.style.opacity = val; });
            });
        }

        public override void Show()
        {
            base.Show();
            UpdateSliderValuesAsync().Forget();
        }

        private async UniTaskVoid UpdateSliderValuesAsync()
        {
            if(_userDataManager == null) return;

            if (!_userDataManager.IsDataLoaded)
                await _userDataManager.InitializeAsync();

            var settings = _userDataManager.SettingsData;
            if (settings == null) return;

            if(_sldMaster != null) _sldMaster.value       = settings.MasterVol;
            if(_sldSFX != null) _sldSFX.value             = settings.SFXVol;
            if(_sldUI != null) _sldUI.value               = settings.UIVol;
            if(_sldMusic != null) _sldMusic.value         = settings.MusicVol;
            if(_sldAmbience != null) _sldAmbience.value   = settings.AmbienceVol;
            if(_sldVoiceChat != null) _sldVoiceChat.value = settings.VoiceChatVol;
            if(_sldNarrator != null) _sldNarrator.value   = settings.NarratorVol;
        }

        private void SetToReset()
        {
            const float defaultVol = 0.5f;

            ApplyDefaultValue(_sldMaster, "MasterVol", defaultVol);
            ApplyDefaultValue(_sldSFX, "SFXVol", defaultVol);
            ApplyDefaultValue(_sldUI, "UIVol", defaultVol);
            ApplyDefaultValue(_sldMusic, "MusicVol", defaultVol);
            ApplyDefaultValue(_sldAmbience, "AmbienceVol", defaultVol);
            ApplyDefaultValue(_sldVoiceChat, "VoiceChatVol", defaultVol);
            ApplyDefaultValue(_sldNarrator, "NarratorVol", defaultVol);
        }

        private void ApplyDefaultValue(Slider slider, string prefKey, float value)
        {
            if(slider == null) return;
            slider.value = value;

            UpdateLocalSettingsData(prefKey, value);
            _audioManager?.SetGroupVolume(prefKey, value);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_btnBack != null) _btnBack.clicked -= OnBackClicked;
        }
    }
}
