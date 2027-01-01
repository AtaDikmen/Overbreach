using System;
using Core.Managers;
using Enums;
using Interfaces;
using UI.Pages;
using UnityEngine;
using VContainer.Unity;

namespace UI.Controllers
{
    public class GameSceneSettingsController : IStartable, IDisposable
    {
        private readonly GameManager _game;
        private readonly IInputService  _inputService;
        private readonly UIManager      _uiManager;
        private          SettingsPage   _settings;
        private          CursorLockMode _previousLock;
        private          bool           _previousVisible;

        public GameSceneSettingsController(IInputService inputService, UIManager uiManager, GameManager game)
        {
            _game = game;
            _inputService = inputService;
            _uiManager    = uiManager;
        }

        public void Start()
        {
            _settings = _uiManager.GetPage<SettingsPage>(UIPageType.Settings);
            if(!_settings) return;
            _inputService.OnEscape += ToggleSettings;
            _settings.Closed       += OnClosed;
            _settings.LeaveConfirmed += _game.LeaveMatch;
        }

        private void ToggleSettings()
        {
            if(_settings.IsOpen)
            {
                if(_settings.CancelLeave()) return;
                if(!_settings.IsRebinding) _uiManager.GoBack();
                return;
            }

            foreach(var hero in Core.Managers.PlayerRegistry.Players)
                if(hero && hero.CombatSystem is Character.Combat.RiftwalkerCombat rift && rift.CancelMap())
                    return;

            foreach(var modal in _uiManager.RegisteredModals)
                if(modal != null && modal.TryCancel())
                    return;

            _previousLock    = Cursor.lockState;
            _previousVisible = Cursor.visible;
            _inputService.SetSettingsOpen(true);
            _settings.ConfigureLeave(_game.CanLeave, _game.IsPractice, _game.CanResume);
            _uiManager.OpenPage(UIPageType.Settings);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }

        private void OnClosed()
        {
            _inputService.SetSettingsOpen(false);
            Cursor.lockState = _previousLock;
            Cursor.visible   = _previousVisible;
        }

        public void Dispose()
        {
            _inputService.OnEscape -= ToggleSettings;
            if(!_settings) return;
            _settings.Closed -= OnClosed;
            _settings.LeaveConfirmed -= _game.LeaveMatch;
        }
    }
}
