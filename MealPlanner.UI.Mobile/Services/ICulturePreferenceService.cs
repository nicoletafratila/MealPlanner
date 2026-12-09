namespace MealPlanner.UI.Mobile.Services
{
    public interface ICulturePreferenceService
    {
        string GetCulture();

        void ApplyStoredCulture();

        void SetCulture(string cultureName);
    }
}
