using MealPlanner.UI.Mobile.Services;
using MealPlanner.UI.Mobile.Views.Controls.Resources;
using Microsoft.Maui.Controls.Shapes;

namespace MealPlanner.UI.Mobile.Views.Controls;

public partial class LanguageSwitcherView : ContentView
{
    private const double FlagWidth = 24;
    private const double FlagHeight = 16;

    private static readonly SupportedLanguage[] SupportedLanguages =
    [
        new SupportedLanguage("en-US", "English", "flag_us.png"),
        new SupportedLanguage("ro-RO", "Română", "flag_ro.png")
    ];

    private readonly Dictionary<string, Border> _flagBorders = [];

    public LanguageSwitcherView()
    {
        InitializeComponent();

        foreach (var language in SupportedLanguages)
        {
            var flagBorder = BuildFlag(language);
            _flagBorders[language.CultureCode] = flagBorder;
            FlagsContainer.Children.Add(flagBorder);
        }

        UpdateState();
    }

    private Border BuildFlag(SupportedLanguage language)
    {
        var image = new Image
        {
            Source = ImageSource.FromFile(language.FlagImageFileName),
            WidthRequest = FlagWidth,
            HeightRequest = FlagHeight,
            Aspect = Aspect.AspectFill
        };

        var border = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Stroke = Colors.Transparent,
            StrokeThickness = 1,
            Padding = 0,
            WidthRequest = FlagWidth,
            HeightRequest = FlagHeight,
            Content = image
        };

        var description = string.Format(LanguageSwitcherViewStrings.SwitchToLanguage, language.NativeName);
        SemanticProperties.SetDescription(border, description);
        ToolTipProperties.SetText(border, description);

        var tap = new TapGestureRecognizer { CommandParameter = language.CultureCode };
        tap.Tapped += OnTapped;
        border.GestureRecognizers.Add(tap);

        return border;
    }

    private async void OnTapped(object? sender, TappedEventArgs e)
    {
        var targetCulture = (string)e.Parameter!;
        var culturePreferenceService = IPlatformApplication.Current!.Services.GetRequiredService<ICulturePreferenceService>();
        if (culturePreferenceService.GetCulture() == targetCulture)
            return;

        culturePreferenceService.SetCulture(targetCulture);
        UpdateState();

        if (Shell.Current is not null)
        {
            await Shell.Current.DisplayAlertAsync(
                LanguageSwitcherViewStrings.RestartRequiredTitle,
                LanguageSwitcherViewStrings.RestartRequiredMessage,
                LanguageSwitcherViewStrings.OkButton);
        }
    }

    private void UpdateState()
    {
        var currentCulture = IPlatformApplication.Current!.Services.GetRequiredService<ICulturePreferenceService>().GetCulture();
        foreach (var (cultureCode, border) in _flagBorders)
            border.Stroke = cultureCode == currentCulture ? Colors.Black : Colors.Transparent;
    }
}
