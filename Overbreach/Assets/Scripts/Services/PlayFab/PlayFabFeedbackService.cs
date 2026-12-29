using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace Services.PlayFab
{
    public class PlayFabFeedbackService
    {
        public async UniTask<(bool isSuccess, string errorMessage)> SendFeedbackAsync(string feedbackText)
        {
            if(string.IsNullOrWhiteSpace(feedbackText))
                return (false, "Suggestion text can not be NULL");

            var request = new ExecuteCloudScriptRequest
                          {
                              FunctionName = "SubmitFeedback",
                              FunctionParameter = new
                                                  {
                                                      feedbackText = feedbackText,
                                                      appVersion   = Application.version,
                                                      platform     = Application.platform.ToString()
                                                  },
                              GeneratePlayStreamEvent = true
                          };

            var tcs = new UniTaskCompletionSource<(bool, string)>();

            PlayFabClientAPI.ExecuteCloudScript(request,
                result =>
                {
                    if(result.Error != null)
                    {
                        tcs.TrySetResult((false, result.Error.Message));
                        return;
                    }
                    if(result.FunctionResult != null)
                    {
                        string functionResult = result.FunctionResult.ToString();

                        // Eğer sunucu "ERROR|" etiketiyle bir metin döndürdüyse:
                        if(functionResult.StartsWith("ERROR|"))
                        {
                            // "ERROR|" kısmını (ilk 6 karakteri) atıp sadece mesajı alıyoruz (Sıfır GC!)
                            string errorMsg = functionResult.Substring(6);
                            tcs.TrySetResult((false, errorMsg));
                            return;
                        }
                    }

                    tcs.TrySetResult((true, string.Empty));
                },
                error => tcs.TrySetResult((false, error.ErrorMessage)));

            return await tcs.Task;
        }
    }
}
