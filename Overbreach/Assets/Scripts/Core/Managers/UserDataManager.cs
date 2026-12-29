using System;
using Core.Data;
using Cysharp.Threading.Tasks;
using Services.PlayFab;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    public class UserDataManager : MonoBehaviour
    {
        private PlayFabUserDataService _userDataService;

        private int  _session;
        private bool _loading;

        public PlayerProgress ProgressData { get; private set; }
        public PlayerLoadout  LoadoutData  { get; private set; }
        public PlayerSettings SettingsData { get; private set; }

        public bool IsDataLoaded { get; private set; }

        public event Action<PlayerProgress> OnDataLoaded;
        [Inject]
        public void Construct(PlayFabUserDataService userDataService)
        {
            _userDataService = userDataService;
        }

        public async UniTask InitializeAsync()
        {
            if(IsDataLoaded)
            {
                OnDataLoaded?.Invoke(ProgressData);
                return;
            }

            int session = _session;
            if(_loading)
            {
                await UniTask.WaitUntil(() => !_loading || session != _session);
                return;
            }

            _loading = true;
            try
            {
                var data = await _userDataService.GetAllUserDataAsync();
                if(session != _session || !data.isSuccess) return;

                ProgressData = data.progress ?? new PlayerProgress();
                LoadoutData  = data.loadout;
                SettingsData = data.settings;
                IsDataLoaded = true;
                if(data.isNewRecord) SaveDefaultsAsync().Forget();
                OnDataLoaded?.Invoke(ProgressData);
            }
            finally
            {
                if(session == _session) _loading = false;
            }
        }

        public void ResetSession()
        {
            _session++;
            _loading     = false;
            IsDataLoaded = false;
            ProgressData = null;
            LoadoutData  = null;
            SettingsData = null;
        }

        public async UniTask RecordMatchAsync(bool won, MatchStatisticManager.PlayerStats stats)
        {
            int session = _session;
            if(!IsDataLoaded) await InitializeAsync();
            if(session != _session || !IsDataLoaded) return;

            var career = ProgressData;
            career.RecordMatch(won, stats.Kills, stats.Deaths, stats.Assists);
            if(await _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyProgress, career)) return;

            await UniTask.Delay(1500, ignoreTimeScale: true);
            if(session == _session && career == ProgressData)
                await _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyProgress, career);
        }

        public void UpdateLoadout(PlayerLoadout newLoadout)
        {
            if(!IsDataLoaded) return;
            LoadoutData = newLoadout;
            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyLoadout, LoadoutData).Forget();
        }

        public UniTask<bool> SaveLoadoutAsync()
        {
            return IsDataLoaded
                ? _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyLoadout, LoadoutData)
                : UniTask.FromResult(false);
        }

        // CareerStats is first written after a completed match.
        private async UniTaskVoid SaveDefaultsAsync()
        {
            await UniTask.WhenAll(
                _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyLoadout, LoadoutData),
                _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeySettings, SettingsData)
            );
        }

        public void SaveSettings()
        {
            if(!IsDataLoaded) return;
            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeySettings, SettingsData).Forget();
            Debug.Log("<color=green>[UserDataManager]</color> Ayarlar PlayFab'e kaydedildi.");
        }
    }
}
