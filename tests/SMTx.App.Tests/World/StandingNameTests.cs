using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using SkiaSharp;
using SMTx.App.Details;
using SMTx.App.Events;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Organisations;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

/// <summary>Alliance names are shown in the colour of the active character's standing towards them.</summary>
public sealed class StandingNameTests
{
    private static readonly AllianceId Example = new(99000001), Other = new(99000002);
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Theory]
    [InlineData(-10, StandingLevel.Terrible, "−10.0")]
    [InlineData(-5, StandingLevel.Bad, "−5.0")]
    [InlineData(5, StandingLevel.Good, "+5.0")]
    [InlineData(10, StandingLevel.Excellent, "+10.0")]
    public void A_name_goes_with_the_standing(double standing, StandingLevel level, string value)
    {
        var app = new TestApp(web: _web);
        Think(app, new Contact(Example.Value, standing));
        Assert.Equal(new NameMark("Example Alliance", level, value), NameMark.Of(app.Situation, Example, "Example Alliance"));
    }

    [Fact]
    public void Nothing_is_marked_without_a_standing()
    {
        var app = new TestApp(web: _web);
        Assert.Null(NameMark.Of(app.Situation, Example, "Example Alliance")); // nobody is signed in
        Think(app, new Contact(Example.Value, 0), new Contact(98000001, -10));
        Assert.Null(NameMark.Of(app.Situation, Example, "Example Alliance"));
        Assert.Null(NameMark.Of(app.Situation, Other, "Other Alliance"));
        Assert.Null(NameMark.Of(app.Situation, null, "Example"));
        Think(app, new Contact(Example.Value, -10));
        Assert.Null(NameMark.Of(app.Situation, Example, null)); // the name is not known yet
    }

    [AvaloniaFact]
    public void Only_the_name_in_a_text_has_the_colour()
    {
        ((SmtxApplication)Application.Current!).ApplyLook(new AppSettings());
        var block = new TextBlock { Text = "Example (Example)" };
        var window = new Window { Content = block };
        window.Show();
        StandingLook.SetMark(block, new NameMark("Example", StandingLevel.Terrible, "−10.0"));
        Dispatcher.UIThread.RunJobs();
        var runs = block.Inlines!.OfType<Run>().ToList();
        Assert.Equal(["Example (", "Example [−10.0]", ")"], runs.Select(run => run.Text));
        Assert.Equal(BrushOf("StandingTerrible"), ((ISolidColorBrush)runs[1].Foreground!).Color);
        Assert.NotEqual(BrushOf("StandingTerrible"), ((ISolidColorBrush)runs[0].Foreground!).Color);
        Assert.Equal("Standings: Terrible", AutomationProperties.GetHelpText(block));

        // The text can change before the mark does.
        block.Text = "Somebody else";
        Assert.Empty(block.Inlines!);
        block.Text = "Example";
        Assert.Single(block.Inlines!);
        StandingLook.SetMark(block, null);
        Assert.Empty(block.Inlines!);
        Assert.Null(AutomationProperties.GetHelpText(block));
        window.Close();
    }

    [Fact]
    public void Every_panel_follows_the_active_character()
    {
        var app = new TestApp(web: _web);
        var details = app.Panel<DetailsViewModel>("details");
        var sovereignty = app.Panel<SovereigntyViewModel>("sovereignty");
        var kills = app.Panel<KillsViewModel>("kills");
        var map = app.Panel<MapViewModel>("map");
        var regions = app.Panel<RegionsViewModel>("regions");
        foreach (var panel in new Panels.PanelViewModel[] { details, sovereignty, kills, map, regions })
        {
            panel.Appear(true);
        }

        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Owner);
        regions.Overlay = regions.Overlays.Single(overlay => overlay.Value == RegionOverlay.Sovereignty);
        app.Navigation.Select(FakeNewEden.Claimed);
        app.Maps.Map("map").Resize(new(800, 600));
        app.Maps.Map("map").ShowRegion(app.Maps.Data[FakeNewEden.Claimed].Region, animate: false);
        _web.Kill(app, 1000, FakeNewEden.Claimed);
        app.Time.Advance(10);
        app.Maps.PickOwner(Example.Value);
        Check(null, null);

        ImmutableArray<CharacterStandings> opinions =
        [
            new("One", new(new(new(98000009), null), [new(Example.Value, -10), new(Other.Value, 5)], [], [])),
            new("Two", new(new(new(98000008), Example), [], [], [])),
        ];
        app.Situation.Take("One", opinions, true);
        Check(StandingLevel.Terrible, StandingLevel.Good);
        app.Situation.Take("Two", opinions, true);
        Check(StandingLevel.Excellent, null);

        void Check(StandingLevel? example, StandingLevel? other)
        {
            Assert.Equal(example, details.Facts.OwnerMark?.Level);
            Assert.Equal(example, details.Facts.Summary.Single(fact => fact.Label == Strings.BackgroundOwner).Mark?.Level);
            Assert.Equal(example, sovereignty.Owners.All.Single(owner => owner.Facts.Id == Example.Value).Mark?.Level);
            Assert.Equal(other, sovereignty.Owners.All.Single(owner => owner.Facts.Id == Other.Value).Mark?.Level);
            Assert.Equal(example, sovereignty.Timers.Defenders.Single(defender => defender.Value == Example).Mark?.Level);
            Assert.Equal(example, kills.Items[0].SenderMark?.Level);
            Assert.Equal((example, example is null ? null : "EXMPL"), (kills.Items[0].TickerMark?.Level, kills.Items[0].TickerMark?.Shown));
            Assert.Equal(other ?? StandingLevel.Neutral, kills.Items[0].Lines[1].Select(word => word.Level).Max());
            Assert.Equal(example, map.PickedOwnerMark?.Level);
            Assert.Equal(example, map.Owners.Items.Single(owner => owner.Id == Example.Value).Mark?.Level);
            var region = regions.Items.Single(item => item.Id == app.Maps.Data[FakeNewEden.Claimed].Region);
            Assert.Equal(example, region.Mark?.Level);
        }
    }

    [Fact]
    public void The_colour_and_the_number_can_be_turned_off()
    {
        var app = new TestApp(web: _web);
        var sovereignty = app.Panel<SovereigntyViewModel>("sovereignty");
        sovereignty.Appear(true);
        app.Maps.Map("map").Resize(new(800, 600));
        app.Maps.Map("map").ShowRegion(app.Maps.Data[FakeNewEden.Claimed].Region, animate: false);
        app.Time.Advance(3);
        Think(app, new Contact(Example.Value, -10));
        app.Time.Advance(3);
        Assert.Equal("[EXMPL] Example Alliance [−10.0]", Mark()?.Shown);

        var options = app.Options<Options.AppearanceOptionsViewModel>("colours");
        Assert.True(options.ColoursAlliances);
        options.ColoursAlliances = false;
        Assert.Null(Mark());
        options.ColoursAlliances = true;
        Assert.Equal("[EXMPL] Example Alliance [−10.0]", Mark()?.Shown);

        NameMark? Mark() => sovereignty.Owners.All.Single(owner => owner.Facts.Id == Example.Value).Mark;
    }

    [Fact]
    public void Systems_in_the_colours_of_their_owners_still_name_them_with_the_standing()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Navigator.Resize(new(800, 600));
        map.Navigator.ShowAll(animate: false);
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Owner);
        app.Time.Advance(3);
        Think(app, new Contact(Example.Value, -10));
        Assert.Equal("Example Alliance [−10.0]", map.Owners.Items.Single(item => item.Id == Example.Value).Mark?.Shown);
        Assert.Equal(new TickerMark("EXMPL", StandingLevel.Terrible), map.Navigator.MapValues.Values.Single(value => value.System == FakeNewEden.Claimed).Ticker);
    }

    [Fact]
    public void An_owner_that_is_a_faction_is_marked_as_npc()
    {
        var app = new TestApp(web: _web);
        var details = app.Panel<DetailsViewModel>("details");
        var map = app.Panel<MapViewModel>("map");
        details.Appear(true);
        map.Appear(true);
        app.Navigation.Select(FakeNewEden.Jita);
        app.Time.Advance(3);
        Assert.EndsWith("Caldari State [NPC]", details.Facts.Owner, StringComparison.Ordinal);
        app.Navigation.Select(FakeNewEden.Claimed);
        Assert.DoesNotContain("[NPC]", details.Facts.Owner, StringComparison.Ordinal);

        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Owner);
        app.Maps.PickOwner(500001);
        Assert.Equal("Only Caldari State [NPC]", map.PickedOwner);
        Assert.Null(map.PickedOwnerMark);
    }

    [Fact]
    public void The_tickers_on_the_map_are_marked()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Sovereignty);
        app.Time.Advance(5);
        Assert.Null(map.Navigator.MapValues.Values.Single(value => value.System == FakeNewEden.Claimed).Ticker);
        Think(app, new Contact(Example.Value, -5));
        app.Time.Advance(5);
        var claimed = map.Navigator.MapValues.Values.Single(value => value.System == FakeNewEden.Claimed);
        Assert.Equal(new TickerMark("EXMPL", StandingLevel.Bad), claimed.Ticker);
        Assert.StartsWith("EXMPL", claimed.Extra, StringComparison.Ordinal);
        Assert.Equal(StandingLevel.Bad, map.Navigator.MapValues.Totals.Single(total => total.Text == "EXMPL").Level);
    }

    [Fact]
    public void Maps_that_name_owners_ask_for_standings_and_do_not_complain_without()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        Assert.False(app.World.IsUsed(WorldParts.Standings));
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Owner);
        app.Time.Advance(5);
        Assert.True(app.World.IsUsed(WorldParts.Standings));
        Assert.Null(map.Problem);
    }

    public static TheoryData<string> Themes => [.. AppThemes.All.Select(theme => theme.Id)];

    [AvaloniaTheory]
    [MemberData(nameof(Themes))]
    public void The_shades_can_be_read_and_told_apart_in_every_theme(string id)
    {
        ((SmtxApplication)Application.Current!).ApplyLook(new AppSettings { Appearance = new(id) });
        var theme = AppThemes.All.Single(theme => theme.Id == id);
        var levels = Enum.GetValues<StandingLevel>().Where(level => level != StandingLevel.Neutral).ToList();
        var colours = levels.Select(level => BrushOf(StandingLook.BrushOf(level))).Select(colour => new SKColor(colour.R, colour.G, colour.B)).ToList();
        Assert.Equal(4, colours.Distinct().Count());
        Assert.All(colours, colour => Assert.All([theme.Background, theme.Panel, theme.Elevated], background => Assert.True(AppTheme.Contrast(colour, background) >= (theme.IsLight ? 4.4 : 3.5), $"{colour} on {background}")));

        // The map follows the theme.
        var map = theme.MapColours;
        Assert.All(levels, level => Assert.All([map.Background, map.CardFill], background =>
            Assert.True(AppTheme.Contrast(ValueColours.OfStandingText(level, !theme.IsLight)!.Value, background) >= 4.4, $"{level} on {background}")));
        ((SmtxApplication)Application.Current).ApplyLook(new AppSettings());
    }

    private static void Think(TestApp app, params Contact[] contacts) => app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), null), contacts, [], []))], false);

    private static Color BrushOf(string key) =>
        Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out object? value) && value is ISolidColorBrush brush ? brush.Color : throw new KeyNotFoundException(key);
}
