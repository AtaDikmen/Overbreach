using Interfaces;
using Enums;
using UnityEngine;
using VContainer.Unity;
using System;

namespace UI.Controllers
{
    public class GameSceneSettingsController : IStartable, IDisposable
    {
        private readonly IInputService _inputService;
        private readonly UIManager     _uiManager;
        private          bool          _isSettingsOpen = false;

        public GameSceneSettingsController(IInputService inputService, UIManager uiManager)
        {
            _inputService = inputService;
            _uiManager    = uiManager;
        }

        public void Start()
        {
            _inputService.OnEscape += ToggleSettings;
        }

        private void ToggleSettings()
        {
            _isSettingsOpen = !_isSettingsOpen;

            if(_isSettingsOpen)
            {
                _uiManager.OpenPage(UIPageType.Settings);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible   = true;
            }
            else
            {
                _uiManager.GoBack();
                HandleCursorOnClose();
            }
        }

        private void HandleCursorOnClose()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        public void Dispose()
        {
            _inputService.OnEscape -= ToggleSettings;
        }
    }
}
