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
        public const string KeyProgress  = "Progress";
        public const string KeyInventory = "Inventory";
        public const string KeyLoadout   = "Loadout";
        public const string KeySettings  = "Settings";

        private const string CurrencyCode = "NX"; 

        // Tüm verileri çeken (veya yoksa varsayılanları oluşturan) metod
        public async UniTask<(bool isSuccess, PlayerProgress progress, PlayerInventory inventory, PlayerLoadout loadout, PlayerSettings settings, bool isNewRecord)> GetAllUserDataAsync()
        {
            var tcs = new UniTaskCompletionSource<(bool, PlayerProgress, PlayerInventory, PlayerLoadout, PlayerSettings, bool)>();

            var request = new GetUserDataRequest 
            { 
                Keys = new List<string> { KeyProgress, KeyInventory, KeyLoadout, KeySettings } 
            };

            PlayFabClientAPI.GetUserData(request,
                result =>
                {
                    bool isNew = false;

                    // Progress (Yoksa oluştur)
                    PlayerProgress progress = null;
                    if (result.Data.TryGetValue(KeyProgress, out var pData))
                        progress = JsonUtility.FromJson<PlayerProgress>(pData.Value);
                    else { progress = new PlayerProgress(); isNew = true; }

                    // Inventory
                    PlayerInventory inventory = null;
                    if (result.Data.TryGetValue(KeyInventory, out var iData))
                        inventory = JsonUtility.FromJson<PlayerInventory>(iData.Value);
                    else { inventory = new PlayerInventory(); isNew = true; }

                    // Loadout
                    PlayerLoadout loadout = null;
                    if (result.Data.TryGetValue(KeyLoadout, out var lData))
                        loadout = JsonUtility.FromJson<PlayerLoadout>(lData.Value);
                    else { loadout = new PlayerLoadout(); isNew = true; }

                    // Settings
                    PlayerSettings settings = null;
                    if (result.Data.TryGetValue(KeySettings, out var sData))
                        settings = JsonUtility.FromJson<PlayerSettings>(sData.Value);
                    else { settings = new PlayerSettings(); isNew = true; }

                    tcs.TrySetResult((true, progress, inventory, loadout, settings, isNew));
                },
                error =>
                {
                    Debug.LogError($"[PlayFab] Veriler çekilemedi: {error.ErrorMessage}");
                    tcs.TrySetResult((false, null, null, null, null, false));
                });

            return await tcs.Task;
        }

        // Bütün veriyi değil, sadece değişen (spesifik) veriyi kaydetmek için esnek metod
        public async UniTask<bool> SaveSpecificDataAsync(string key, object data)
        {
            var tcs  = new UniTaskCompletionSource<bool>();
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

        // ... GetVirtualCurrencyAsync metodu aynı kalacak ...
        public async UniTask<(bool isSuccess, int balance)> GetVirtualCurrencyAsync()
        {
            var tcs = new UniTaskCompletionSource<(bool, int)>();
            PlayFabClientAPI.GetUserInventory(new GetUserInventoryRequest(),
                result => {
                    int balance = result.VirtualCurrency != null && result.VirtualCurrency.TryGetValue(CurrencyCode, out int value) ? value : 0;
                    tcs.TrySetResult((true, balance));
                },
                error => { tcs.TrySetResult((false, 0)); });
            return await tcs.Task;
        }
    }
}