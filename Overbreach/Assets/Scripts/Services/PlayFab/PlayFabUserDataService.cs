using System.Collections.Generic;
using Core.Data;
using Cysharp.Threading.Tasks;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace Services.PlayFab
{
    public class PlayFabUserDataService
    {
        // Key İsimleri (PlayFab panelinde bu isimlerle görünecek)
        public const string KeyProgress = "CareerStats";
        public const string KeyLoadout  = "Loadout";
        public const string KeySettings = "Settings";


        // Tüm verileri çeken (veya yoksa varsayılanları oluşturan) metod
        public async UniTask<(bool isSuccess, PlayerProgress progress, PlayerLoadout loadout, PlayerSettings settings, bool isNewRecord)> GetAllUserDataAsync()
        {
            var tcs = new UniTaskCompletionSource<(bool, PlayerProgress, PlayerLoadout, PlayerSettings, bool)>();

            var request = new GetUserDataRequest
                          {
                              Keys = new List<string> { KeyProgress, KeyLoadout, KeySettings }
                          };

            PlayFabClientAPI.GetUserData(request,
                result =>
                {
                    bool isNew = false;

                    // Progress (Yoksa oluştur)
                    PlayerProgress progress = null;
                    if(result.Data.TryGetValue(KeyProgress, out var pData))
                        progress  = JsonUtility.FromJson<PlayerProgress>(pData.Value);
                    else progress = new PlayerProgress();

                    // Loadout
                    PlayerLoadout loadout = null;
                    if(result.Data.TryGetValue(KeyLoadout, out var lData))
                        loadout = JsonUtility.FromJson<PlayerLoadout>(lData.Value);
                    else
                    {
                        loadout = new PlayerLoadout();
                        isNew   = true;
                    }

                    // Settings
                    PlayerSettings settings = null;
                    if(result.Data.TryGetValue(KeySettings, out var sData))
                        settings = JsonUtility.FromJson<PlayerSettings>(sData.Value);
                    else
                    {
                        settings = new PlayerSettings();
                        isNew    = true;
                    }

                    tcs.TrySetResult((true, progress, loadout, settings, isNew));
                },
                error =>
                {
                    Debug.LogError($"[PlayFab] Veriler çekilemedi: {error.ErrorMessage}");
                    tcs.TrySetResult((false, null, null, null, false));
                });

            return await tcs.Task;
        }

        // Bütün veriyi değil, sadece değişen (spesifik) veriyi kaydetmek için esnek metod
        public async UniTask<bool> SaveSpecificDataAsync(string key, object data)
        {
            var    tcs  = new UniTaskCompletionSource<bool>();
            string json = JsonUtility.ToJson(data);

            var request = new UpdateUserDataRequest
                          {
                              Data = new Dictionary<string, string> { { key, json } }
                          };

            PlayFabClientAPI.UpdateUserData(request,
                result => tcs.TrySetResult(true),
                error =>
                {
                    Debug.LogError($"[PlayFab] {key} kaydedilemedi: {error.ErrorMessage}");
                    tcs.TrySetResult(false);
                });

            return await tcs.Task;
        }
    }
}
