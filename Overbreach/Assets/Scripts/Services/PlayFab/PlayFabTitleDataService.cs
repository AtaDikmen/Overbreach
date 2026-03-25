using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace Services.PlayFab
{
    public class PlayFabTitleDataService
    {
        /// <summary>
        /// PlayFab Title Data'dan minimum versiyon ve güncelleme linkini çeker.
        /// PlayFab Panelinde Key olarak "MinRequiredVersion" ve "UpdateUrl" olmalıdır.
        /// </summary>
        public async UniTask<(bool isSuccess, string minRequiredVersion, string updateUrl)> GetVersionDataAsync()
        {
            var tcs = new UniTaskCompletionSource<(bool, string, string)>();

            PlayFabClientAPI.GetTitleData(new GetTitleDataRequest
                                          {
                                              Keys = new List<string> { "MinRequiredVersion", "UpdateUrl" }
                                          },
                result =>
                {
                    result.Data.TryGetValue("MinRequiredVersion", out string minVer);
                    result.Data.TryGetValue("UpdateUrl", out string updateUrl);

                    tcs.TrySetResult((true, minVer, updateUrl));
                },
                error =>
                {
                    Debug.LogError($"[PlayFab] Title Data çekilemedi: {error.ErrorMessage}");
                    tcs.TrySetResult((false, null, null));
                });

            return await tcs.Task;
        }
    }
}
