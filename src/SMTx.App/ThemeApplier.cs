using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using SkiaSharp;
using SMTx.App.Settings;
using SMTx.Map;

namespace SMTx.App;

/// <summary>
/// Applies the theme, sizes and density to the app. The brushes in Theme/Tokens.axaml stay the same objects and only change colour, so everything drawn with them
/// updates at once and no view, panel or window has to be recreated.
/// </summary>
internal sealed class ThemeApplier(Application app)
{
    // The colours from Tokens.axaml, which each theme starts from.
    private readonly Dictionary<SolidColorBrush, Color> _original = [];
    private (string? Theme, float Text, InterfaceDensity Density, bool StrongFocus)? _applied;

    public void Apply(AppSettings settings)
    {
        var look = settings.Look;
        var theme = AppThemes.Current(settings);
        var wanted = (theme.Id, settings.TextSize, look.Density, look.StrongFocus);

        // Settings change all the time, and every resource that is set makes all controls look it up again.
        if (_applied == wanted)
        {
            return;
        }

        if (_applied?.Text != settings.TextSize || _applied?.Density != look.Density)
        {
            Size(settings.TextSize, look.Density);
        }

        if (_applied?.Theme != theme.Id)
        {
            Colour(theme);
        }

        if (_applied?.Theme != theme.Id || _applied?.StrongFocus != look.StrongFocus)
        {
            app.Resources["SystemControlFocusVisualPrimaryThickness"] = new Thickness(look.StrongFocus ? 3 : 2);
            app.Resources["SystemControlFocusVisualPrimaryBrush"] = new SolidColorBrush(Of(look.StrongFocus ? theme.Text : theme.Accent));
            app.Resources["SystemControlFocusVisualSecondaryBrush"] = new SolidColorBrush(Of(theme.Background));
        }

        _applied = wanted;
    }

    private static Color Of(SKColor colour) => Color.FromRgb(colour.Red, colour.Green, colour.Blue);

    private static SKColor Of(Color colour) => new(colour.R, colour.G, colour.B);

    private void Colour(AppTheme theme)
    {
        var variant = theme.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;

        var fluent = app.Styles.OfType<FluentTheme>().FirstOrDefault();
        if (fluent is not null)
        {
            ColourOwnControls(fluent, theme, variant);
        }

        if (app.Resources.MergedDictionaries.OfType<IResourceProvider>().Select(Tokens).FirstOrDefault(found => found is not null) is { } tokens
            && tokens.ThemeDictionaries[variant] is ResourceDictionary brushes)
        {
            var named = new Dictionary<string, SKColor>
            {
                ["WindowBackground"] = theme.Background,
                ["PanelBackground"] = theme.Panel,
                ["ElevatedSurface"] = theme.Elevated,
                ["ControlHover"] = theme.Hover,
                ["ControlSelected"] = theme.Selected,
                ["PrimaryText"] = theme.Text,
                ["SecondaryText"] = theme.SecondaryText,
                ["MutedText"] = theme.MutedText,
                ["DefaultBorder"] = theme.Border,
                ["AccentPrimary"] = theme.Accent,
                ["TextOnAccent"] = theme.OnAccent,
            };
            foreach (string key in brushes.Keys.OfType<string>().ToList())
            {
                if (brushes.TryGetResource(key, variant, out object? value) && value is SolidColorBrush brush)
                {
                    if (named.TryGetValue(key, out var colour))
                    {
                        brush.Color = Of(colour);
                        _original.TryAdd(brush, default);
                    }
                }
            }

            // Brushes named for their meaning. An alias is one of the brushes above.
            foreach (string key in brushes.Keys.OfType<string>().ToList())
            {
                if (!named.ContainsKey(key) && brushes.TryGetResource(key, variant, out object? value) && value is SolidColorBrush brush && _original.GetValueOrDefault(brush, brush.Color) is { A: > 0 } usual)
                {
                    _original.TryAdd(brush, usual);
                    brush.Color = Of(theme.Readable(Of(usual)));
                }
            }
        }

        app.RequestedThemeVariant = variant;
    }

    /// <summary>
    /// Colours Avalonia's own controls. Its palette works out the shades of the accent and passes them on, but its other brushes read their colours only once. Those
    /// brushes are named after the part of the palette they show, so each gets that part's colour.
    /// </summary>
    private void ColourOwnControls(FluentTheme fluent, AppTheme theme, ThemeVariant variant)
    {
        if (fluent.Palettes.TryGetValue(variant, out var palette))
        {
            palette.Accent = Of(theme.Accent);
        }

        var between = theme.IsLight ? theme.Panel : MapTheme.Mix(theme.Background, theme.Panel, 0.5f);
        (string Part, SKColor Colour)[] parts =
        [
            ("Region", theme.Background),
            ("BaseHigh", theme.Text),
            ("BaseMediumHigh", MapTheme.Mix(theme.SecondaryText, theme.Text, 0.5f)),
            ("BaseMedium", theme.SecondaryText),
            ("BaseMediumLow", MapTheme.Mix(theme.MutedText, theme.Panel, 0.2f)),
            ("BaseLow", theme.Border),
            ("ChromeMedium", theme.Panel),
            ("ChromeMediumLow", theme.Panel),
            ("ChromeLow", theme.Panel),
            ("AltHigh", theme.IsLight ? theme.Panel : theme.Background),
            ("AltMediumHigh", between),
            ("AltMedium", between),
            ("AltMediumLow", between),
            ("AltLow", between),
        ];
        foreach (var (part, colour) in parts)
        {
            app.Resources[$"System{part}Color"] = Of(colour);
        }

        // Avalonia treats light as its default variant.
        var themes = fluent.Resources.ThemeDictionaries;
        if (!themes.TryGetValue(variant, out var found) && !themes.TryGetValue(ThemeVariant.Default, out found))
        {
            return;
        }

        foreach (string key in ((ResourceDictionary)found).Keys.OfType<string>().Where(key => key.StartsWith("System", StringComparison.Ordinal)).ToList())
        {
            foreach (var (part, colour) in parts)
            {
                if (key.EndsWith(part + "Brush", StringComparison.Ordinal) && found.TryGetResource(key, variant, out object? value) && value is SolidColorBrush brush)
                {
                    brush.Color = Of(colour);
                }
            }
        }
    }

    private static ResourceDictionary? Tokens(IResourceProvider provider) => provider switch
    {
        ResourceDictionary { ThemeDictionaries.Count: > 0 } found => found,
        ResourceDictionary outer => outer.MergedDictionaries.Select(Tokens).FirstOrDefault(found => found is not null),
        Avalonia.Markup.Xaml.Styling.ResourceInclude include => Tokens(include.Loaded),
        _ => null,
    };

    /// <summary>Sets the sizes used by Theme/Controls.axaml, the docking library and Avalonia's own controls.</summary>
    private void Size(float text, InterfaceDensity density)
    {
        var resources = app.Resources;
        resources["ControlContentThemeFontSize"] = 14.0 * text;
        resources["SmallFontSize"] = 12.0 * text;
        resources["LargeFontSize"] = 20.0 * text;
        resources["DockFontSizeNormal"] = 13.0 * text;

        // Compact, comfortable, touch
        void Set(string key, double compact, double comfortable, double touch) => resources[key] = Pick(compact, comfortable, touch);
        void Pad(string key, Thickness compact, Thickness comfortable, Thickness touch) => resources[key] = Pick(compact, comfortable, touch);
        T Pick<T>(T compact, T comfortable, T touch) => density switch { InterfaceDensity.Compact => compact, InterfaceDensity.Touch => touch, _ => comfortable };

        Set("ToolSize", 24, 28, 40);
        Set("RowToolSize", 22, 26, 40);
        Set("ActionColumn", 128, 128, 176);
        Set("ActionHeight", 25, 30, 40);
        Set("WideActionHeight", 28, 34, 44);
        Set("RowHeight", 26, 34, 46);
        Set("TabHeight", 27, 32, 42);
        Set("SectionHeight", 24, 28, 38);
        Set("SectionButtonHeight", 26, 32, 42);
        Set("BoxHeight", 25, 30, 40);
        Set("StatusHeight", 20, 24, 36);
        Set("MenuItemHeight", 23, 26, 42);
        Pad("MenuItemPadding", new(10, 1), new(10, 3), new(14, 8));
        Pad("ToolbarPadding", new(4, 2), new(6, 4), new(8, 6));
        Pad("RowPadding", new(9, 3, 10, 3), new(9, 6, 12, 6), new(9, 10, 12, 10));

        Set("DockDocumentTabItemMinHeight", 26, 30, 42);
        Set("DockToolTabItemMinHeight", 24, 28, 40);
        Set("DockCloseButtonSize", 18, 20, 32);
        Set("DockChromeButtonWidth", 24, 26, 40);
        Set("DockChromeButtonHeight", 22, 24, 36);
        Pad("DockToolTabItemPadding", new(8, 0), new(8, 0), new(10, 11));
        Pad("DockToolTabItemSelectedPadding", new(8, 0), new(8, 0), new(10, 11));
        Pad("DockCrossMargin", new(5), new(5.5), new(10));
        Pad("DockChromeButtonPadding", new(7, 6), new(7, 6), new(13, 11));

        Set("ButtonHeight", 0, 0, 40);
        Set("MenuBarHeight", 28, 32, 44);
        Set("ComboBoxMinHeight", 26, 32, 42);
        Set("TextControlThemeMinHeight", 26, 32, 42);
        Set("CheckBoxMinHeight", 26, 32, 42);
        Set("RadioButtonMinHeight", 26, 32, 42);
        Set("MenuFlyoutThemeMinHeight", 26, 32, 42);
        Pad("ButtonPadding", new(8, 3, 8, 3), new(8, 5, 8, 6), new(14, 10));
        Pad("MenuFlyoutItemThemePaddingNarrow", new(11, 2), new(11, 4, 11, 5), new(14, 11));
        Pad("MenuFlyoutItemThemePadding", new(11, 2), new(11, 4, 11, 5), new(14, 11));
        Pad("MenuBarItemPadding", new(9, 3), new(10, 4), new(14, 11));
        Pad("ListBoxItemPadding", new(10, 4), new(12, 9, 12, 12), new(14, 13));
    }
}
