using System;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.Localization.Settings;

namespace Services.Localization
{
    public interface ILocalizationService
    {
        event Action    OnLanguageChanged;
        UniTask<string> GetLocalizedStringAsync(LocalizationTable table, string key, TextCase textCase = TextCase.AsIs, params object[] args);
        UniTask         ChangeLanguageAsync(int                   localeIndex);
    }

    public class UnityLocalizationService : ILocalizationService, IDisposable
    {
        public event Action OnLanguageChanged;

        public UnityLocalizationService()
        {
            LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
        }

        public async UniTask<string> GetLocalizedStringAsync(LocalizationTable table, string key, TextCase textCase = TextCase.AsIs, params object[] args)
        {
            await LocalizationSettings.InitializationOperation.ToUniTask();

            var    tableName       = table.ToString();
            var    stringOperation = LocalizationSettings.StringDatabase.GetLocalizedStringAsync(tableName, key, args);
            string localizedText   = await stringOperation.ToUniTask();

            return ApplyCase(localizedText, textCase);
        }

        public async UniTask ChangeLanguageAsync(int localeIndex)
        {
            await LocalizationSettings.InitializationOperation.ToUniTask();

            if(localeIndex >= 0 && localeIndex < LocalizationSettings.AvailableLocales.Locales.Count)
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.Locales[localeIndex];
            }
        }

        private void OnSelectedLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            OnLanguageChanged?.Invoke();
        }

        public void Dispose()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
        }

        private string ApplyCase(string text, TextCase textCase)
        {
            if(string.IsNullOrEmpty(text)) return text;

            var culture = LocalizationSettings.SelectedLocale.Identifier.CultureInfo;

            return textCase switch
                   {
                       TextCase.Upper     => text.ToUpper(culture),
                       TextCase.Lower     => text.ToLower(culture),
                       TextCase.TitleCase => culture.TextInfo.ToTitleCase(text.ToLower(culture)),
                       _                  => text
                   };
        }
    }
}
