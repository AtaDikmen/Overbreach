using Audio;
using Enums;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class SettingsPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Settings;

        private AudioPoolManager _audioManager;
        private UIManager        _uiManager;

        private Button _btnBack;
        private Button _btnDefaults;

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
        public void Construct(AudioPoolManager audioManager, UIManager uiManager)
        {
            _audioManager = audioManager;
            _uiManager    = uiManager;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _btnBack     = root.Q<Button>("Btn_Back");
            _btnDefaults = root.Q<Button>("Btn_SetToDefault");

            _btnTabAudio    = root.Q<Button>("Btn_TabAudio");
            _btnTabGraphics = root.Q<Button>("Btn_TabGraphics");
            _btnTabControls = root.Q<Button>("Btn_TabControls");

            // Img_Selected'ları Tab_{Settings} parent'ları üzerinden buluyoruz.
            _imgAudioSelected    = root.Q<VisualElement>("Tab_Audio")?.Q<VisualElement>("Img_Selected");
            _imgGraphicsSelected = root.Q<VisualElement>("Tab_Graphics")?.Q<VisualElement>("Img_Selected");
            _imgControlsSelected = root.Q<VisualElement>("Tab_Controls")?.Q<VisualElement>("Img_Selected");

            _conAudio    = root.Q<VisualElement>("Con_AudioSettings");
            _conGraphics = root.Q<VisualElement>("Con_GraphicsSettings");
            _conControls = root.Q<VisualElement>("Con_ControlsSettings");

            // Slider Referansları
            _sldMaster    = root.Q<Slider>("Sld_MasterVol");
            _sldSFX       = root.Q<Slider>("Sld_SFXVol");
            _sldUI        = root.Q<Slider>("Sld_UIVol");
            _sldMusic     = root.Q<Slider>("Sld_MusicVol");
            _sldAmbience  = root.Q<Slider>("Sld_AmbienceVol");
            _sldVoiceChat = root.Q<Slider>("Sld_VoiceChatVol");
            _sldNarrator  = root.Q<Slider>("Sld_NarratorVol");

            RegisterCallbacks();

            // --- BAŞLANGIÇ DURUMU (DEFAULT STATE) ---

            // Tüm göstergeleri önce gizle
            if(_imgAudioSelected != null) _imgAudioSelected.style.display       = DisplayStyle.None;
            if(_imgGraphicsSelected != null) _imgGraphicsSelected.style.display = DisplayStyle.None;
            if(_imgControlsSelected != null) _imgControlsSelected.style.display = DisplayStyle.None;

            // Ses Ayarları başlangıçta aktif olsun
            _currentActiveContainer = _conAudio;
            _currentActiveIndicator = _imgAudioSelected;

            if(_currentActiveIndicator != null) _currentActiveIndicator.style.display = DisplayStyle.Flex;

            if(_conGraphics != null) _conGraphics.style.display = DisplayStyle.None;
            if(_conControls != null) _conControls.style.display = DisplayStyle.None;

            base.Hide();
        }

        private void RegisterCallbacks()
        {
            if(_btnBack != null) _btnBack.clicked += OnBackClicked;

            // SwitchTab fonksiyonuna artık Container ile birlikte ilgili Image (Indicator) da gönderiliyor.
            if(_btnTabAudio != null) _btnTabAudio.clicked       += () => SwitchTab(_conAudio, _imgAudioSelected);
            if(_btnTabGraphics != null) _btnTabGraphics.clicked += () => SwitchTab(_conGraphics, _imgGraphicsSelected);
            if(_btnTabControls != null) _btnTabControls.clicked += () => SwitchTab(_conControls, _imgControlsSelected);
            if(_btnDefaults != null) _btnDefaults.clicked       += SetToDefaults;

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
                PlayerPrefs.SetFloat(prefKey, val);
                _audioManager?.SetGroupVolume(prefKey, val);
            });
        }

        private void OnBackClicked()
        {
            PlayerPrefs.Save();
            _uiManager.GoBack();
        }

        private void SwitchTab(VisualElement targetContainer, VisualElement targetIndicator)
        {
            // Aynı sekmeye tekrar basılmışsa işlemi durdur
            if(targetContainer == null || _currentActiveContainer == targetContainer) return;

            if(_currentActiveIndicator != null)
                _currentActiveIndicator.style.display = DisplayStyle.None;

            _currentActiveIndicator = targetIndicator;

            if(_currentActiveIndicator != null)
                _currentActiveIndicator.style.display = DisplayStyle.Flex;


            // --- İÇERİKLERİ DEĞİŞTİR ---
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
            UpdateSliderValues();
        }

        private void UpdateSliderValues()
        {
            if(_sldMaster != null) _sldMaster.value       = PlayerPrefs.GetFloat("MasterVol", 1f);
            if(_sldSFX != null) _sldSFX.value             = PlayerPrefs.GetFloat("SFXVol", 1f);
            if(_sldUI != null) _sldUI.value               = PlayerPrefs.GetFloat("UIVol", 1f);
            if(_sldMusic != null) _sldMusic.value         = PlayerPrefs.GetFloat("MusicVol", 1f);
            if(_sldAmbience != null) _sldAmbience.value   = PlayerPrefs.GetFloat("AmbienceVol", 1f);
            if(_sldVoiceChat != null) _sldVoiceChat.value = PlayerPrefs.GetFloat("VoiceChatVol", 1f);
            if(_sldNarrator != null) _sldNarrator.value   = PlayerPrefs.GetFloat("NarratorVol", 1f);
        }

        private void SetToDefaults()
        {
            const float defaultVol = 0.5f;

            ApplyDefaultValue(_sldMaster, "MasterVol", defaultVol);
            ApplyDefaultValue(_sldSFX, "SFXVol", defaultVol);
            ApplyDefaultValue(_sldUI, "UIVol", defaultVol);
            ApplyDefaultValue(_sldMusic, "MusicVol", defaultVol);
            ApplyDefaultValue(_sldAmbience, "AmbienceVol", defaultVol);
            ApplyDefaultValue(_sldVoiceChat, "VoiceChatVol", defaultVol);
            ApplyDefaultValue(_sldNarrator, "NarratorVol", defaultVol);

            PlayerPrefs.Save();
        }

        private void ApplyDefaultValue(Slider slider, string prefKey, float value)
        {
            if(slider == null) return;
            slider.value = value;
            PlayerPrefs.SetFloat(prefKey, value);
            _audioManager?.SetGroupVolume(prefKey, value);
        }

        private void OnDestroy()
        {
            if(_btnBack != null) _btnBack.clicked -= OnBackClicked;
        }
    }
}
