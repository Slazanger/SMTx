using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SkiaSharp;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "smtx-tests-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_folder, "settings.json");

    [Fact]
    public void Choices_come_back_after_a_restart()
    {
        var layout = new SavedLayout(new SavedArea(AreaKind.Tabs, Panels: ["map"], IsMain: true), [], [new SavedFold("details", WindowEdge.Left)]);
        using (var settings = new SettingsService(_folder, TimeProvider.System))
        {
            settings.Change(s => (s with { Language = "zh-Hans", TextSize = 1.25f, Markers = SystemMarkers.IceBelts | SystemMarkers.Invasion, Layout = layout })
                .WithMap("map-2", new SavedMap(LayoutKind.Geographic, 1.5f, -2, 3)));
        }

        using var again = new SettingsService(_folder, TimeProvider.System);

        Assert.Null(again.LoadProblem);
        Assert.Equal(("zh-Hans", 1.25f, SystemMarkers.IceBelts | SystemMarkers.Invasion), (again.Current.Language, again.Current.TextSize, again.Current.Markers));
        Assert.Equal(new SavedMap(LayoutKind.Geographic, 1.5f, -2, 3), again.Current.Map("map-2"));
        Assert.Equal("details", again.Current.Layout?.Folded?[0].Panel);
        Assert.Equal(["settings.json"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Fact]
    public void Anything_missing_from_the_file_has_its_default()
    {
        Write("{}");
        using var settings = new SettingsService(_folder, TimeProvider.System);

        Assert.Null(settings.LoadProblem);
        Assert.Equal(new AppSettings(), settings.Current);
    }

    [Fact]
    public void Region_names_are_on_in_files_and_workspaces_from_before_there_was_an_option_and_stay_off_once_turned_off()
    {
        Write("""{"version":4,"workspace":"Hunt","ownWorkspace":{"range":true}}""");
        using (var settings = new SettingsService(_folder, TimeProvider.System))
        {
            Assert.True(settings.Current.MapOptions.RegionNames);
            Assert.True(settings.Current.OwnWorkspace!.RegionNames);
            settings.Change(s => s with { RegionNames = false });
        }

        using var again = new SettingsService(_folder, TimeProvider.System);
        Assert.False(again.Current.MapOptions.RegionNames);
    }

    [Fact]
    public void Constellation_borders_are_turned_off_once_in_files_from_before_that_was_usual()
    {
        Write("""{"version":1,"textSize":1.5,"constellationBorders":true,"workspace":"Hunt","ownWorkspace":{"constellationBorders":true,"range":true}}""");
        using (var settings = new SettingsService(_folder, TimeProvider.System))
        {
            Assert.Null(settings.LoadProblem);
            Assert.False(settings.Current.ConstellationBorders);
            Assert.False(settings.Current.OwnWorkspace!.ConstellationBorders);
            Assert.True(settings.Current.OwnWorkspace.Range);
            Assert.Equal(1.5f, settings.Current.TextSize);
            settings.Change(s => s with { ConstellationBorders = true });
        }

        using var again = new SettingsService(_folder, TimeProvider.System);
        Assert.True(again.Current.ConstellationBorders);
    }

    /// <summary>Up to version 2 the file said "no" for everybody who had never touched the option.</summary>
    [Fact]
    public void Three_security_colours_become_the_default_once_and_can_be_turned_off()
    {
        Write("""{"version":2,"simpleSecurity":false,"constellationBorders":true,"ownWorkspace":{"constellationBorders":true}}""");
        using (var settings = new SettingsService(_folder, TimeProvider.System))
        {
            Assert.True(settings.Current.SimpleSecurity);
            Assert.True(settings.Current.ConstellationBorders);
            Assert.True(settings.Current.OwnWorkspace!.ConstellationBorders);
            settings.Change(s => s with { SimpleSecurity = false });
        }

        using var again = new SettingsService(_folder, TimeProvider.System);
        Assert.False(again.Current.SimpleSecurity);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("""{"version":99}""")]
    public void A_file_that_cannot_be_read_is_reported_and_kept(string content)
    {
        Write(content);
        using (var settings = new SettingsService(_folder, TimeProvider.System))
        {
            Assert.NotNull(settings.LoadProblem);
            settings.Change(s => s with { TextSize = 2 });
        }

        Assert.Equal(content, System.IO.File.ReadAllText(Path.Combine(_folder, "settings.unreadable.json")));
        Assert.Contains("\"textSize\": 2", System.IO.File.ReadAllText(File), StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_another_program_holds_is_never_overwritten()
    {
        Write("""{"textSize":1.5}""");
        using (var held = new FileStream(File, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            using var settings = new SettingsService(_folder, TimeProvider.System);
            Assert.NotNull(settings.LoadProblem);
            held.Dispose();
            settings.Change(s => s with { TextSize = 2 });
            settings.Save();
        }

        Assert.Equal("""{"textSize":1.5}""", System.IO.File.ReadAllText(File));
    }

    [Fact]
    public void Failing_to_save_is_reported()
    {
        // A file where the folder should be.
        System.IO.File.WriteAllText(_folder, "");
        using var settings = new SettingsService(_folder, TimeProvider.System);
        string? problem = null;
        settings.Failed += text => problem = text;

        settings.Change(s => s with { TextSize = 2 });
        settings.Save();

        Assert.NotNull(problem);
    }

    [Fact]
    public void A_scheme_of_the_players_own_keeps_every_colour()
    {
        var saved = ColourSchemes.Save("mine", "Mine", MapTheme.Classic with { Gate = new SKColor(1, 2, 3) });
        string json = JsonSerializer.Serialize(new AppSettings(Schemes: [saved], Scheme: "mine"), SettingsJson.Default.AppSettings);
        var settings = JsonSerializer.Deserialize(json, SettingsJson.Default.AppSettings)!;

        Assert.Equal(MapTheme.Classic with { Gate = new SKColor(1, 2, 3) }, ColourSchemes.Current(settings).Theme);
        Assert.Equal(AppThemes.All[0].MapColours, ColourSchemes.Current(settings with { Scheme = "gone" }).Theme);
    }

    [Theory]
    [InlineData("dark", "graphite", "app")]
    [InlineData("light", "light-grey", "app")]
    [InlineData("classic", "graphite", "classic")]
    [InlineData("gone", "graphite", "gone")]
    public void An_app_that_was_light_because_of_its_map_stays_light(string scheme, string theme, string now)
    {
        Write($$"""{"version":3,"scheme":"{{scheme}}","simpleSecurity":false,"textSize":1.5}""");
        using var settings = new SettingsService(_folder, TimeProvider.System);

        Assert.Equal((theme, now), (AppThemes.Current(settings.Current).Id, settings.Current.Scheme));
        Assert.Equal((1.5f, false), (settings.Current.TextSize, settings.Current.SimpleSecurity));
    }

    [Fact]
    public void A_theme_is_remembered_and_one_that_is_not_known_is_ash()
    {
        using (var settings = new SettingsService(_folder, TimeProvider.System))
        {
            Assert.Equal("ash", AppThemes.Current(settings.Current).Id);
            settings.Change(s => s with { Appearance = new("slate", InterfaceDensity.Touch, 0.8f, 0.5f, true, true), Workspace = "Hunt" });
            settings.Save();
        }

        using var again = new SettingsService(_folder, TimeProvider.System);
        Assert.Equal(new AppearanceSettings("slate", InterfaceDensity.Touch, 0.8f, 0.5f, true, true), again.Current.Look);
        Assert.Equal("Hunt", again.Current.Workspace);
        Assert.Equal("ash", AppThemes.Current(again.Current with { Appearance = new("neon") }).Id);
        Assert.Equal("ash", AppThemes.Current(again.Current with { Appearance = new(null!) }).Id);
    }

    [Fact]
    public void Text_size_goes_step_by_step_and_stops_at_the_ends()
    {
        Assert.Equal(1.1f, TextSizeSteps.Next(1, larger: true));
        Assert.Equal(0.9f, TextSizeSteps.Next(1, larger: false));
        Assert.Equal(AppSettings.LargestText, TextSizeSteps.Next(AppSettings.LargestText, larger: true));
        Assert.Equal(AppSettings.SmallestText, TextSizeSteps.Next(AppSettings.SmallestText, larger: false));
    }

    public static TheoryData<string> OtherLanguages => [.. AppLanguage.All.Skip(1).Select(language => language.Code)];

    [Theory]
    [MemberData(nameof(OtherLanguages))]
    public void Every_text_exists_in_every_language_with_the_same_places_to_fill_in(string code)
    {
        var english = Read("Strings.resx");
        var other = Read($"Strings.{code}.resx");
        var properties = typeof(Strings).GetProperties().Where(p => p.PropertyType == typeof(string)).Select(p => p.Name).Order();

        Assert.Equal(properties, english.Keys.Order());
        Assert.Equal(properties, other.Keys.Order());
        Assert.All(other, text => Assert.False(string.IsNullOrWhiteSpace(text.Value), text.Key));
        Assert.All(english, text => Assert.Equal(Places(text.Value), Places(other[text.Key])));
        Strings.Culture = CultureInfo.GetCultureInfo(code);
        Assert.Equal(other["PanelMap"], Strings.PanelMap); // the build includes them
        Strings.Culture = CultureInfo.GetCultureInfo("en");

        static Dictionary<string, string> Read(string name) =>
            XDocument.Load(Path.Combine(ProjectFile.FindRoot(), "src", "SMTx.App", "Resources", name)).Root!.Elements("data")
                .ToDictionary(e => e.Attribute("name")!.Value, e => e.Element("value")!.Value);
        static string Places(string text) => string.Concat(Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order());
    }

    [Fact]
    public void Every_language_of_the_map_data_can_be_chosen() =>
        Assert.Equal(Enum.GetValues<NameLanguage>(), AppLanguage.All.Select(language => language.Names));

    [Theory]
    [InlineData("fr", "de-DE", "fr")]
    [InlineData(null, "de-AT", "de")]
    [InlineData(null, "zh-TW", "zh-Hans")] // the export has only simplified Chinese
    [InlineData(null, "pt-BR", "en")]
    [InlineData("gone", "ko-KR", "ko")]
    public void Without_a_choice_the_language_of_the_system_is_used(string? chosen, string system, string expected) =>
        Assert.Equal(expected, AppLanguage.Choose(chosen, CultureInfo.GetCultureInfo(system)).Code);

    public void Dispose()
    {
        if (System.IO.File.Exists(_folder))
        {
            System.IO.File.Delete(_folder);
        }
        else if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private void Write(string content)
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, content);
    }
}
