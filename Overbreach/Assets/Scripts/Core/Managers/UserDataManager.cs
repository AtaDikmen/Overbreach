using System;
using Core.Data;
using Cysharp.Threading.Tasks;
using Services.PlayFab;
using Sortify;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    public class UserDataManager : MonoBehaviour
    {
        private PlayFabUserDataService _userDataService;

        // Parçalanmış Veriler
        public PlayerProgress  ProgressData  { get; private set; }
        public PlayerInventory InventoryData { get; private set; }
        public PlayerLoadout   LoadoutData   { get; private set; }
        public PlayerSettings  SettingsData  { get; private set; }

        public int  CurrentCoins { get; private set; }
        public bool IsDataLoaded { get; private set; }

        public event Action<PlayerProgress> OnDataLoaded;
        public event Action<int>            OnCoinsChanged;
        public event Action<int, int>       OnLevelChanged;
        public event Action<string>         OnItemUnlocked;

        [Header("Debug Settings")]
        public string debugItemID = "twr_tesla";
        public int debugCurrencyAmount = 100;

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
                OnCoinsChanged?.Invoke(CurrentCoins);
                return;
            }

            IsDataLoaded = false;

            var (dataResult, currencyResult) = await UniTask.WhenAll(
                _userDataService.GetAllUserDataAsync(),
                _userDataService.GetVirtualCurrencyAsync()
            );

            if(dataResult.isSuccess)
            {
                ProgressData  = dataResult.progress;
                InventoryData = dataResult.inventory ?? new PlayerInventory();
                InventoryData.IncludeStarterContent();
                LoadoutData  = dataResult.loadout;
                SettingsData = dataResult.settings;

                CurrentCoins = currencyResult.balance;
                IsDataLoaded = true;

                OnDataLoaded?.Invoke(ProgressData);
                OnCoinsChanged?.Invoke(CurrentCoins);

                // Eğer yeni kayıt ise (Key'lerden biri bile eksikse), hepsini varsayılan olarak yazdır
                if(dataResult.isNewRecord)
                {
                    Debug.Log("<color=yellow>[UserDataManager]</color> Eksik veya yeni hesap tespit edildi, PlayFab'e yazılıyor...");
                    SaveAllDataAsync().Forget();
                }
            }
        }

        // Sadece Progress'i günceller ve kaydeder
        public void AddXP(int amount)
        {
            if(!IsDataLoaded || amount <= 0) return;

            ProgressData.XP += amount;

            int requiredXpForNextLevel = ProgressData.Level * 1000;
            if(ProgressData.XP >= requiredXpForNextLevel)
            {
                ProgressData.XP -= requiredXpForNextLevel;
                int oldLevel = ProgressData.Level;
                ProgressData.Level++;

                OnLevelChanged?.Invoke(oldLevel, ProgressData.Level);
            }

            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyProgress, ProgressData).Forget();
        }

        public async UniTaskVoid GrantMatchRewardAsync(bool isVictory)
        {
            if(!IsDataLoaded) return;

            // 1. CloudScript'i tetikle ve sonucu bekle
            var result = await _userDataService.ProcessMatchRewardViaCloudAsync(isVictory);

            // 2. Eğer sunucu işlemi başarıyla yaptıysa, RAM'deki bakiyeyi 'Sunucunun Gerçek Bakiyesiyle' eşitle
            if(result.isSuccess)
            {
                CurrentCoins = result.newBalance;
                OnCoinsChanged?.Invoke(CurrentCoins); // UI anında güncellenir
            }
        }

        public bool TrySpendCurrency(int amount)
        {
            if(!IsDataLoaded || amount <= 0) return false;
            if(CurrentCoins < amount) return false; // Bakiye yetersiz

            CurrentCoins -= amount;
            OnCoinsChanged?.Invoke(CurrentCoins);

            _userDataService.SubtractVirtualCurrencyAsync(amount).Forget();
            return true;
        }

        // Inventory sorgusu
        public bool IsItemUnlocked(string itemID)
        {
            // Temporary free class rotation. Leave saved ownership untouched.
            if(itemID?.StartsWith("class_", StringComparison.Ordinal) == true) return true;
            return IsDataLoaded && InventoryData.UnlockedItems.Contains(itemID);
        }

        // Sadece Inventory'i günceller ve kaydeder
        public void UnlockItem(string itemID)
        {
            if(!IsDataLoaded || InventoryData.UnlockedItems.Contains(itemID)) return;

            InventoryData.UnlockedItems.Add(itemID);
            OnItemUnlocked?.Invoke(itemID);

            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyInventory, InventoryData).Forget();
        }

        public void UpdateLoadout(PlayerLoadout newLoadout)
        {
            if(!IsDataLoaded) return;
            LoadoutData = newLoadout;
            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyLoadout, LoadoutData).Forget();
        }

        public void SaveLoadout()
        {
            if(!IsDataLoaded) return;
            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyLoadout, LoadoutData).Forget();
        }

        // İlk girişte tüm verileri oluşturmak için
        private async UniTaskVoid SaveAllDataAsync()
        {
            await UniTask.WhenAll(
                _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyProgress, ProgressData),
                _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyInventory, InventoryData),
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

        // --- DEBUG BUTONLARI ---
        [Button("Unlock Item")]
        public void DebugUnlockItem()
        {
            if(IsDataLoaded) UnlockItem(debugItemID);
        }

        [Button("Delete Item")]
        public void DebugRemoveItem()
        {
            if(!IsDataLoaded || !InventoryData.UnlockedItems.Contains(debugItemID)) return;
            InventoryData.UnlockedItems.Remove(debugItemID);
            _userDataService.SaveSpecificDataAsync(PlayFabUserDataService.KeyInventory, InventoryData).Forget();
            Debug.Log($"<color=red>[Debug]</color> '{debugItemID}' silindi.");
        }

        // ... AddCurrency ve SpendCurrency metodları aynı kalacak ...
    }
}
