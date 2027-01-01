using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Tests;

/// <summary>Themes, sizes and how they affect the map.</summary>
public sealed class ThemeTests
{
    private static readonly string[] Meanings = ["StatusGood", "StatusUpdating", "StatusAttention", "StatusError"];
    private static readonly string[] Vivid = ["VividGood", "VividUpdating", "VividAttention", "VividError"];

    public static TheoryData<string> Ids => [.. AppThemes.All.Select(theme => theme.Id)];

    [Fact]
    public void There_are_six_themes_and_ash_is_the_usual_one()
    {
        Assert.Equal(["ash", "graphite", "midnight", "carbon", "slate", "light-grey"], AppThemes.All.Select(theme => theme.Id));
        Assert.Equal(AppThemes.All[0].Id, new AppSettings().Look.Theme);
        Assert.Equal(["light-grey"], AppThemes.All.Where(theme => theme.IsLight).Select(theme => theme.Id));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Text_can_be_read_on_every_background(string id)
    {
        var theme = AppThemes.All.Single(theme => theme.Id == id);
        foreach (var background in new[] { theme.Background, theme.Panel, theme.Elevated, theme.Hover, theme.Selected })
        {
            Assert.True(AppTheme.Contrast(theme.Text, background) >= 6, $"text on {background}");
            Assert.True(AppTheme.Contrast(theme.SecondaryText, background) >= 4, $"secondary text on {background}");
        }

        foreach (var background in new[] { theme.Background, theme.Panel })
        {
            Assert.True(AppTheme.Contrast(theme.MutedText, background) >= (theme.IsLight ? 4.5 : 3), $"muted text on {background}");
            Assert.True(AppTheme.Contrast(theme.Accent, background) >= (theme.IsLight ? 4.5 : 3), $"accent on {background}");
        }

        Assert.True(AppTheme.Contrast(theme.OnAccent, theme.Accent) >= 4.5);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Ids))]
    public void Colours_with_a_meaning_can_be_seen_in_every_theme(string id)
    {
        Use(new AppSettings { Appearance = new(id) });
        var theme = AppThemes.All.Single(theme => theme.Id == id);

        Assert.All(Meanings, key => Assert.All(new[] { theme.Background, theme.Panel, theme.Elevated }, background =>
            Assert.True(AppTheme.Contrast(Of(key), background) >= (theme.IsLight ? 4.4 : 3.5), $"{key} on {background}")));
        Assert.Equal(Meanings.Length, Meanings.Select(Of).Distinct().Count());

        // The vivid colours stand out more than the usual ones.
        Assert.All(Meanings.Zip(Vivid), pair => Assert.True(AppTheme.Contrast(Of(pair.Second), theme.Panel) > AppTheme.Contrast(Of(pair.First), theme.Panel), pair.Second));
        Use(new AppSettings());
    }

    [AvaloniaFact]
    public async Task Another_theme_changes_what_is_open_and_makes_nothing_new()
    {
        // Animations are off, so that the map is already where it should be.
        var app = new TestApp(new AppSettings { Appearance = new(Still: true) });
        Use(app.Settings.Current);
        app.Settings.Changed += _ => Use(app.Settings.Current);
        var view = new ShellView { DataContext = app.Shell };
        var window = new Window { Width = 1300, Height = 800, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        app.Navigation.ShowSystem(TestApp.Jita);
        var map = window.GetVisualDescendants().OfType<MapControl>().First();
        var before = (map, map.Navigator, map.Navigator!.Camera, map.Navigator.Selected, app.Shell.Workspaces.Current.Id);
        var error = Of("StatusError");
        var options = app.Options<AppearanceOptionsViewModel>("colours");

        foreach (var choice in options.Themes.Skip(1).Append(options.Themes[0]))
        {
            choice.PickCommand.Execute(null);
            await app.Maps.ApplyAsync(NameLanguage.English);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal([choice], options.Themes.Where(theme => theme.IsChosen));
            Assert.Equal(choice.Theme.Background, Of("WindowBackground"));
            Assert.Equal(choice.Theme.Panel, Of("PanelBackground"));
            Assert.Equal(choice.Theme.Elevated, Of("ToolTipBackground"));
            Assert.Equal(choice.Theme.Panel, Of("MenuFlyoutPresenterBackground"));
            Assert.Equal(choice.Theme.Accent, Of("SystemControlFocusVisualPrimaryBrush"));
            Assert.Equal(choice.Theme.Map, map.MapTheme.Background);
            Assert.Equal(choice.Theme.IsLight ? ThemeVariant.Light : ThemeVariant.Dark, window.ActualThemeVariant);

            // Avalonia's own controls take their colours from its palette.
            Assert.Equal(choice.Theme.Text, Of("SystemControlForegroundBaseHighBrush"));
            Assert.Equal(choice.Theme.Accent, Of("SystemControlHighlightAccentBrush"));
            Assert.Equal(choice.Theme.Text, Of("TextControlForeground"));
            Assert.Equal(choice.Theme.Text, Of("CheckBoxForegroundUnchecked"));
            Assert.Contains(window.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("toolbar") && border.Background is ISolidColorBrush brush && Of(brush.Color) == choice.Theme.Panel);
            var now = window.GetVisualDescendants().OfType<MapControl>().First();
            Assert.Equal(before, (now, now.Navigator, now.Navigator!.Camera, now.Navigator.Selected, app.Shell.Workspaces.Current.Id));
        }

        // Switching through the other themes leaves nothing behind.
        Assert.Equal(error, Of("StatusError"));
        window.Close();
    }

    [AvaloniaFact]
    public void Density_changes_sizes_and_stays_apart_from_the_theme()
    {
        var button = new Button { Classes = { "tool" }, Content = "x" };
        var window = new Window { Content = new StackPanel { Children = { button } } };
        window.Show();
        double Height(InterfaceDensity density)
        {
            Use(new AppSettings { Appearance = new("ash", density) });
            Dispatcher.UIThread.RunJobs();
            return button.Bounds.Height;
        }

        var (compact, comfortable, touch) = (Height(InterfaceDensity.Compact), Height(InterfaceDensity.Comfortable), Height(InterfaceDensity.Touch));
        Assert.True(compact < comfortable && comfortable < touch && touch >= 40, $"{compact}, {comfortable}, {touch}");
        Use(new AppSettings());
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("graphite")]
    [InlineData("light-grey")]
    public void The_list_of_schemes_keeps_what_the_player_picks(string theme)
    {
        var own = ColourSchemes.Save("mine", "Mine", MapTheme.Classic);
        var app = new TestApp(new AppSettings { Appearance = new(theme), Scheme = "dark", Schemes = [own] });
        var options = app.Options<AppearanceOptionsViewModel>("colours");
        var window = new Window { Width = 500, Height = 900, Content = new AppearanceOptionsView { DataContext = options } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "SchemeBox");
        Assert.Equal("dark", (box.SelectedItem as ColourScheme)?.Id);

        foreach (string id in new[] { "app", "light", "mine", "dark", "classic", "app", "dark", "app" })
        {
            box.SelectedIndex = options.Schemes.Select(scheme => scheme.Id).ToList().IndexOf(id);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((id, id), (app.Settings.Current.Scheme, (box.SelectedItem as ColourScheme)?.Id));
        }

        // The scheme that follows the theme now has other colours, but it is still the selected one.
        foreach (var choice in options.Themes.Reverse())
        {
            choice.PickCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(("app", "app"), (app.Settings.Current.Scheme, (box.SelectedItem as ColourScheme)?.Id));
        }

        options.CopySchemeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((options.Schemes[^1].Id, options.Schemes[^1].Id), (app.Settings.Current.Scheme, (box.SelectedItem as ColourScheme)?.Id));
        options.DeleteSchemeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(("app", "app"), (app.Settings.Current.Scheme, (box.SelectedItem as ColourScheme)?.Id));

        window.Close();
    }

    [Fact]
    public async Task A_map_follows_the_app_unless_it_has_its_own_colours()
    {
        var app = new TestApp();
        var options = app.Options<AppearanceOptionsViewModel>("colours");
        Assert.Equal(AppThemes.All[0].MapColours, app.Maps.Theme);

        options.Themes.Single(theme => theme.Theme.IsLight).PickCommand.Execute(null);
        await app.Maps.ApplyAsync(NameLanguage.English);
        Assert.Equal(MapTheme.Light, app.Maps.Theme);

        options.Scheme = options.Schemes.Single(scheme => scheme.Id == "dark");
        await app.Maps.ApplyAsync(NameLanguage.English);
        Assert.Equal((MapTheme.Dark, true), (app.Maps.Theme, AppThemes.Current(app.Settings.Current).IsLight));
        Assert.Equal(MapTheme.Dark, options.MapColours);
    }

    [Fact]
    public async Task Fainter_systems_and_gates_leave_routes_and_what_is_picked_alone()
    {
        var app = new TestApp();
        var options = app.Options<AppearanceOptionsViewModel>("colours");
        (options.Nodes, options.Connections) = (60, 50);
        await app.Maps.ApplyAsync(NameLanguage.English);

        var (theme, usual) = (app.Maps.Theme, AppThemes.All[0].MapColours);
        Assert.True(AppTheme.Contrast(theme.Gate, theme.Background) < AppTheme.Contrast(usual.Gate, usual.Background));
        Assert.True(AppTheme.Contrast(theme.Body(SKColors.Lime), theme.Background) < AppTheme.Contrast(SKColors.Lime, theme.Background));
        Assert.Equal(usual with { Gate = theme.Gate, ConstellationGate = theme.ConstellationGate, RegionGate = theme.RegionGate, NodeBrightness = 0.6f }, theme);

        // Whatever the settings file says, systems stay visible.
        var none = ColourSchemes.ForMaps(new AppSettings { Appearance = new(Nodes: 0, Connections: -1) });
        Assert.Equal(AppearanceSettings.MinNodes, none.NodeBrightness);
        Assert.NotEqual(none.Background, none.Gate);
    }

    [Fact]
    public async Task Without_motion_the_map_is_there_at_once()
    {
        var app = new TestApp();
        var map = app.Panel<MapViewModel>("map").Navigator;
        map.Resize(new SKSize(800, 600));
        app.Options<AppearanceOptionsViewModel>("colours").Still = true;
        await app.Maps.ApplyAsync(NameLanguage.English);

        app.Navigation.ShowSystem(TestApp.Jita);
        Assert.False(map.Moving);
        Assert.True(map.Shows(TestApp.Jita));
        Assert.False(map.Travel.Moves);
    }

    private static void Use(AppSettings settings) => ((SmtxApplication)Application.Current!).ApplyLook(settings);

    private static SKColor Of(Color colour) => new(colour.R, colour.G, colour.B);

    private static SKColor Of(string key) =>
        Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out object? value) && value is ISolidColorBrush brush ? Of(brush.Color) : throw new KeyNotFoundException(key);

    /// <summary>An owner whose background is a medium grey is the hardest case for the lines.</summary>
    [Fact]
    public void Gates_stand_out_from_the_background_of_owners_on_dark_maps()
    {
        foreach (var theme in AppThemes.All.Where(theme => !theme.IsLight).Select(theme => theme.MapColours).Append(MapTheme.Classic))
        {
            var background = theme.SystemBackground(new SKColor(128, 128, 128, 55));
            var below = MapTheme.Mix(theme.Background, background.WithAlpha(255), background.Alpha / 255f);
            Assert.All([theme.Gate, theme.ConstellationGate], gate => Assert.True(AppTheme.Contrast(gate, below) >= 3));
        }
    }
}
