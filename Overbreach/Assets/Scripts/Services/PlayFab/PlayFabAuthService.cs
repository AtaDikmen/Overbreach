using System;
using Cysharp.Threading.Tasks;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace Services.PlayFab
{
    public class PlayFabAuthService
    {
        private const string BaseAuthGuidKey = "PlayFab_Auth_GUID";

        // Her ParrelSync klonu için benzersiz bir anahtar üreten property
        private string AuthGuidKey
        {
            get
            {
#if UNITY_EDITOR
                return BaseAuthGuidKey + "_" + Application.dataPath.GetHashCode();
#else
                return BaseAuthGuidKey;
#endif
            }
        }

        public async UniTask<(bool isSuccess, bool needsDisplayName, string errorMessage)> TryAutoLoginAsync()
        {
            if(!PlayerPrefs.HasKey(AuthGuidKey))
                return (false, false, string.Empty);

            var request = new LoginWithCustomIDRequest
                          {
                              CustomId              = PlayerPrefs.GetString(AuthGuidKey),
                              CreateAccount         = false,
                              InfoRequestParameters = new GetPlayerCombinedInfoRequestParams { GetPlayerProfile = true }
                          };

            var tcs = new UniTaskCompletionSource<(bool, bool, string)>();

            PlayFabClientAPI.LoginWithCustomID(request,
                result =>
                {
                    bool needsName = string.IsNullOrEmpty(result.InfoResultPayload?.PlayerProfile?.DisplayName);
                    tcs.TrySetResult((true, needsName, string.Empty));
                },
                error =>
                {
                    if(error.Error == PlayFabErrorCode.AccountNotFound) Logout();
                    tcs.TrySetResult((false, false, error.ErrorMessage));
                });

            return await tcs.Task;
        }

        public async UniTask<(bool isSuccess, bool needsDisplayName, string errorMessage)> LoginWithEmailAsync(string email, string password)
        {
            var request = new LoginWithEmailAddressRequest
                          {
                              Email                 = email,
                              Password              = password,
                              InfoRequestParameters = new GetPlayerCombinedInfoRequestParams { GetPlayerProfile = true }
                          };

            var tcs = new UniTaskCompletionSource<(bool, bool, string)>();

            PlayFabClientAPI.LoginWithEmailAddress(request,
                result =>
                {
                    LinkCustomIdAsync().Forget();
                    bool needsName = string.IsNullOrEmpty(result.InfoResultPayload?.PlayerProfile?.DisplayName);
                    tcs.TrySetResult((true, needsName, string.Empty));
                },
                error => tcs.TrySetResult((false, false, GenerateErrorMessage(error))));

            return await tcs.Task;
        }

        public async UniTask<(bool isSuccess, string errorMessage)> RegisterAsync(string email, string password)
        {
            var request = new RegisterPlayFabUserRequest
                          {
                              Email                       = email,
                              Password                    = password,
                              RequireBothUsernameAndEmail = false // Sadece E-posta ve şifre yeterli
                          };

            var tcs = new UniTaskCompletionSource<(bool, string)>();

            PlayFabClientAPI.RegisterPlayFabUser(request,
                result =>
                {
                    LinkCustomIdAsync().Forget();
                    tcs.TrySetResult((true, string.Empty));
                },
                error => tcs.TrySetResult((false, GenerateErrorMessage(error))));

            return await tcs.Task;
        }

        // YENİ: Display Name Güncelleme Fonksiyonu
        public async UniTask<(bool isSuccess, string errorMessage)> UpdateDisplayNameAsync(string displayName)
        {
            var request = new UpdateUserTitleDisplayNameRequest { DisplayName = displayName };
            var tcs     = new UniTaskCompletionSource<(bool, string)>();

            PlayFabClientAPI.UpdateUserTitleDisplayName(request,
                result => tcs.TrySetResult((true, string.Empty)),
                error => tcs.TrySetResult((false, GenerateErrorMessage(error))));

            return await tcs.Task;
        }

        private async UniTaskVoid LinkCustomIdAsync()
        {
            string guid = PlayerPrefs.GetString(AuthGuidKey, Guid.NewGuid().ToString());
            PlayerPrefs.SetString(AuthGuidKey, guid);
            PlayerPrefs.Save();

            var request = new LinkCustomIDRequest { CustomId = guid, ForceLink = true };
            var tcs     = new UniTaskCompletionSource<bool>();

            PlayFabClientAPI.LinkCustomID(request, res => tcs.TrySetResult(true), err => tcs.TrySetResult(false));
            await tcs.Task;
        }

        public void Logout()
        {
            PlayFabClientAPI.ForgetAllCredentials();
            PlayerPrefs.DeleteKey(AuthGuidKey);
            PlayerPrefs.Save();
        }

        private string GenerateErrorMessage(PlayFabError error)
        {
            return error.Error switch
                   {
                       PlayFabErrorCode.InvalidEmailAddress      => "Geçersiz e-posta adresi.",
                       PlayFabErrorCode.InvalidPassword          => "Geçersiz şifre.",
                       PlayFabErrorCode.AccountNotFound          => "Böyle bir hesap bulunamadı.",
                       PlayFabErrorCode.EmailAddressNotAvailable => "Bu e-posta adresi zaten kullanımda.",
                       PlayFabErrorCode.NameNotAvailable         => "Bu kullanıcı adı zaten alınmış.",
                       _                                         => error.ErrorMessage
                   };
        }
    }
}
