using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine.Localization.Settings;

namespace Services.Localization
{
    public interface ILocalizationService
    {
        UniTask<string> GetLocalizedStringAsync(LocalizationTable table, string key, TextCase textCase = TextCase.AsIs, params object[] args);
    }

    public class UnityLocalizationService : ILocalizationService
    {
        public async UniTask<string> GetLocalizedStringAsync(LocalizationTable table, string key, TextCase textCase = TextCase.AsIs, params object[] args)
        {
            await LocalizationSettings.InitializationOperation.ToUniTask();

            var    tableName       = table.ToString();
            var    stringOperation = LocalizationSettings.StringDatabase.GetLocalizedStringAsync(tableName, key, args);
            string localizedText   = await stringOperation.ToUniTask();

            return ApplyCase(localizedText, textCase);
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
