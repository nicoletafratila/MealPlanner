using System.Globalization;

namespace MealPlanner.UI.Mobile.Services
{
    public class CulturePreferenceService : ICulturePreferenceService
    {
        private const string PreferenceKey = "AppCulture";
        private const string DefaultCulture = "en-US";

        public string GetCulture() => Preferences.Default.Get(PreferenceKey, DefaultCulture);

        public void ApplyStoredCulture() => ApplyCulture(GetCulture());

        public void SetCulture(string cultureName)
        {
            Preferences.Default.Set(PreferenceKey, cultureName);
            ApplyCulture(cultureName);
        }

        private static void ApplyCulture(string cultureName)
        {
            var uiCulture = new CultureInfo(cultureName);
            var formattingCulture = new CultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentCulture = formattingCulture;
            CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
            CultureInfo.CurrentCulture = formattingCulture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
