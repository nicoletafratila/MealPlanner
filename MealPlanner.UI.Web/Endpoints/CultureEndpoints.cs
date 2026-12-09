using Microsoft.AspNetCore.Localization;

namespace MealPlanner.UI.Web.Endpoints
{
    public static class CultureEndpoints
    {
        public static void MapCultureEndpoints(this WebApplication app)
        {
            app.MapGet("/culture/set", (HttpContext context, string culture, string redirectUri) =>
            {
                // Culture (formatting) stays fixed at en-US — only UICulture (translations) follows the
                // user's choice, so switching language never changes how dates/numbers round-trip to the APIs.
                context.Response.Cookies.Append(
                    CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture: "en-US", uiCulture: culture)),
                    new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true });

                return Results.LocalRedirect(redirectUri);
            });
        }
    }
}
