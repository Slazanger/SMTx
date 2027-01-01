using System.Net;
using SkiaSharp;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class ValueCalculatorTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Theory]
    [InlineData(ValueKind.Ratting, 30004759, "1.5k", null)]
    [InlineData(ValueKind.Travel, 30000142, "2.0k", "Kills: 15")]
    [InlineData(ValueKind.Travel, 30000144, "12k", null)]
    [InlineData(ValueKind.Sovereignty, 30004759, "5.8", "EXMPL · 18:20")]
    [InlineData(ValueKind.War, 30002813, "45", "Rearguard")]
    [InlineData(ValueKind.Insurgency, 30002813, "42", "Suppression 10")]
    public void Each_subject_puts_its_value_on_the_systems(ValueKind kind, int system, string text, string? extra)
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(kind));
        app.Time.Advance(5);

        Assert.Equal((kind, null), (map.Navigator.MapValues.Kind, map.Problem));
        Assert.Equal((text, extra), Assert.Single(map.Navigator.MapValues.Values, value => value.System == new SystemId(system)) is var found ? (found.Text, found.Extra) : default);
        Assert.DoesNotContain(map.Navigator.MapValues.Values, value => value.Text == "0");
    }

    [Theory]
    [InlineData(BackgroundKind.Owner, 3)]
    [InlineData(BackgroundKind.Incursions, 2)]
    [InlineData(BackgroundKind.Occupier, 1)]
    public void The_background_covers_the_systems_it_is_about(BackgroundKind kind, int systems)
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Security, kind));
        app.Time.Advance(1);
        Assert.Equal(systems, map.Navigator.MapValues.Background.Length);
        Assert.All(map.Navigator.MapValues.Background, mark => Assert.InRange(mark.Colour.Alpha, 1, 200));
    }

    [Fact]
    public void Constellations_get_the_total_and_for_sovereignty_the_owner_of_most_systems()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Travel));
        app.Time.Advance(1);
        var kimotoro = app.Maps.Data[FakeNewEden.Jita].Constellation;
        Assert.Equal("14k", Assert.Single(map.Navigator.MapValues.Totals, total => total.Constellation == kimotoro).Text);

        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Sovereignty);
        app.Time.Advance(5);
        Assert.Contains(map.Navigator.MapValues.Totals, total => total.Text == "EXMPL");
    }

    [Fact]
    public void Timers_start_and_end_without_any_news()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Security, BackgroundKind.Timers));
        app.Time.Advance(1);
        Assert.Equal(ValueColours.Soon, ColourAt(FakeNewEden.Claimed));
        Assert.Equal(ValueColours.Campaign, ColourAt(FakeNewEden.Next));

        app.Time.Advance(21 * 60);
        Assert.Equal(ValueColours.Now, ColourAt(FakeNewEden.Claimed));

        // The timer has ended, although the server reports nothing new. Only the constellation of the fight is still coloured there.
        app.Time.Advance(4 * 3600);
        Assert.Equal(ValueColours.Campaign, ColourAt(FakeNewEden.Claimed));

        SKColor ColourAt(SystemId system) => map.Navigator.MapValues.Background.Single(mark => mark.System == system).Colour.WithAlpha(255);
    }

    [Fact]
    public void Standings_need_a_signed_in_character()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Security, BackgroundKind.Standings));
        app.Time.Advance(1);
        Assert.Equal(Strings.ValueNeedsSignIn, map.Problem);
        Assert.Empty(map.Navigator.MapValues.Background);

        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), new AllianceId(99000001)), [], [new Contact(99000002, -10)], []))], false);
        Assert.Null(map.Problem);
        Assert.Equal([ValueColours.OfStanding(2), ValueColours.OfStanding(-2)], new[] { FakeNewEden.Claimed, FakeNewEden.Next }.Select(system => map.Navigator.MapValues.Background.Single(mark => mark.System == system).Colour.WithAlpha(255)));
    }

    [Fact]
    public void An_owner_without_a_standing_is_not_marked_but_a_neutral_one_is()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Security, BackgroundKind.Standings));
        app.Time.Advance(1);
        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), null), [new Contact(99000002, 0)], [], []))], false);
        Assert.Null(map.Problem);
        var mark = Assert.Single(map.Navigator.MapValues.Background);
        Assert.Equal((FakeNewEden.Next, ValueColours.OfStanding(0)), (mark.System, mark.Colour.WithAlpha(255)));
    }

    [Fact]
    public void Standings_can_be_the_colour_of_the_systems()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Standings));
        app.Time.Advance(1);
        Assert.Equal(Strings.ValueNeedsSignIn, map.Problem);
        Assert.Empty(map.Navigator.MapValues.Values);

        // The first owner is not a contact.
        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), null), [new Contact(99000002, 0)], [], []))], false);
        Assert.Null(map.Problem);
        var neutral = Assert.Single(map.Navigator.MapValues.Values);
        Assert.Equal((FakeNewEden.Next, "", ValueColours.OfStanding(0)), (neutral.System, neutral.Text, neutral.Colour));

        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), new AllianceId(99000001)), [], [new Contact(99000002, -7.5)], []))], false);
        app.Time.Advance(5);
        Assert.Equal([("", ValueColours.OfStanding(2)), ("", ValueColours.OfStanding(-2))], new[] { FakeNewEden.Claimed, FakeNewEden.Next }
            .Select(system => map.Navigator.MapValues.Values.Single(value => value.System == system)).Select(value => (value.Text, value.Colour)));
        Assert.Equal("EXMPL", map.Navigator.MapValues.Values.Single(value => value.System == FakeNewEden.Claimed).Extra);
        Assert.Empty(map.Navigator.MapValues.Background);
    }

    [Fact]
    public void The_overview_says_what_a_region_thinks_of_the_character()
    {
        var app = new TestApp(web: _web);
        var regions = app.Panel<RegionsViewModel>("regions");
        regions.Appear(true);
        app.Time.Advance(1);
        Assert.All(regions.Items, region => Assert.Equal(region.Faction, region.Detail));

        // One system out of many is not enough for a standing.
        app.Situation.Take("Example", [new("Example", new(new(new(98000009), null), [new(99000001, 10)], [], []))], false);
        Assert.All(regions.Items, region => Assert.Null(region.Standing));

        var delve = app.Maps.Data[FakeNewEden.Claimed].Region;
        var systems = app.Maps.Data.Systems.Where(system => system.Region == delve).ToList();
        string claims = string.Join(",", systems.Take(systems.Count / 2).Select(system =>
            """{"solar_system_id":ID,"claim":{"alliance":{"alliance_id":99000001,"corporation_id":98000001,"is_capital_system":false}}}""".Replace("ID", system.Id.ToString(), StringComparison.Ordinal)));
        _web.Put("/sovereignty/systems", $$"""{"solar_systems":[{{claims}}]}""");
        app.Time.Advance(2 * 3600);
        var item = regions.Items.Single(region => region.Id == delve);
        Assert.InRange(item.Standing!.Value, 4.5, 5);
        Assert.StartsWith(Strings.StandingGood, item.Detail, StringComparison.Ordinal);
        Assert.Equal(ValueColours.OfStanding(1), item.Edge);
    }

    [Fact]
    public void The_legend_has_the_markers_that_are_on()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        Assert.Contains(map.Legend, item => item.Name == Strings.MarkerIce);
        app.Settings.Change(settings => settings with { Layers = settings.Layers with { Markers = SystemMarkers.All & ~SystemMarkers.IceBelts } });
        Assert.DoesNotContain(map.Legend, item => item.Name == Strings.MarkerIce);
        Assert.Contains(map.Legend, item => item.Name == Strings.ColourHostile);
    }

    [Fact]
    public void The_change_of_NPC_kills_shows_after_two_counts()
    {
        var app = new TestApp(web: _web);
        _web.Put("/universe/system_kills", """[{"system_id":30000142,"ship_kills":0,"pod_kills":0,"npc_kills":40},{"system_id":30004759,"ship_kills":0,"pod_kills":0,"npc_kills":1540}]""", HttpStatusCode.OK, $"Expires: {app.Time.GetUtcNow().AddHours(1):R}");
        _web.Put("/universe/system_jumps", "[]", HttpStatusCode.OK, $"Expires: {app.Time.GetUtcNow().AddHours(1):R}");
        var map = Show(app, new MapLook(ValueKind.Ratting, BackgroundKind.NpcChange));
        app.Time.Advance(1);
        Assert.Equal(Strings.ValueNeedsHour, map.Problem);

        _web.Put("/universe/system_kills", """[{"system_id":30000142,"ship_kills":0,"pod_kills":0,"npc_kills":240}]""", HttpStatusCode.OK, $"Expires: {app.Time.GetUtcNow().AddHours(2):R}");
        app.Time.Advance(3700);
        Assert.Null(map.Problem);
        Assert.Equal([ValueColours.More, ValueColours.Fewer], new[] { FakeNewEden.Jita, FakeNewEden.Claimed }.Select(system => map.Navigator.MapValues.Background.Single(mark => mark.System == system).Colour.WithAlpha(255)));
        Assert.Equal("+200 in an hour", map.Navigator.MapValues.Values.Single(value => value.System == FakeNewEden.Jita).Extra);
    }

    [Fact]
    public void Only_a_map_that_is_seen_asks_for_data()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.War);
        app.Time.Advance(10);
        Assert.Equal((0, Strings.ValueWaiting), (_web.Count("/fw/systems"), map.Problem));

        map.Appear(true);
        app.Time.Advance(1);
        Assert.Equal((1, null), (_web.Count("/fw/systems"), map.Problem));
        map.Appear(true); // when the map is moved, the new place appears before the old one goes
        map.Appear(false);
        Assert.True(map.IsShown);
        map.Appear(false);
        app.Time.Advance(7200);
        Assert.Equal(1, _web.Count("/fw/systems"));
    }

    [Fact]
    public void The_same_data_again_draws_nothing_again()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Sovereignty, BackgroundKind.Owner));
        app.Time.Advance(5);
        var before = map.Navigator.MapValues;
        app.Time.Advance(301);
        Assert.True(_web.Count("/sovereignty/systems") > 1);
        Assert.Same(before, map.Navigator.MapValues);
    }

    [Fact]
    public void Each_map_remembers_its_own_subject()
    {
        var app = new TestApp(web: _web);
        Show(app, new MapLook(ValueKind.Travel, BackgroundKind.Owner));
        Assert.Equal(ValueKind.Security, app.Panel<MapViewModel>("map-2").Value.Value);
        app.Maps.SaveViews();
        Assert.Equal((ValueKind.Travel, BackgroundKind.Owner), (app.Settings.Current.Map("map").Value, app.Settings.Current.Map("map").Background));

        var next = new TestApp(app.Settings.Current);
        Assert.Equal((ValueKind.Travel, BackgroundKind.Owner), (next.Panel<MapViewModel>("map").Value.Value, next.Panel<MapViewModel>("map").Background.Value));
        Assert.Equal(Strings.ValueNoInternet, next.Panel<MapViewModel>("map").Problem);
    }

    [Fact]
    public void The_system_panel_says_everything_that_is_known()
    {
        var app = new TestApp(web: _web);
        var details = app.Panel<DetailsViewModel>("details");
        details.Appear(true);
        app.Navigation.Select(FakeNewEden.Claimed);
        app.Time.Advance(1);
        _ = (details.News.All, details.Facts.All); // requests the names
        app.Time.Advance(2);

        var news = details.News.All.ToDictionary(fact => fact.Label, fact => fact.Value);
        Assert.Equal("Example Alliance\nCapital system", details.Facts.All.Single(fact => fact.Label == Strings.BackgroundOwner).Value);
        Assert.Equal("5.8\nStrategic 4, military 5, industrial 2", news[Strings.Defence]);
        Assert.Equal("18:20 to 21:30 (EVE time), in 20 min", news[Strings.Vulnerable]);
        Assert.Equal("Station freeport\nStarts in 1 d 1 h, at 19:30 (EVE time)", news[Strings.Campaign]);
        Assert.Equal(["0", "0", "0", "1,540"], details.Hour.Metrics.Select(metric => metric.Value));

        app.Navigation.Select(FakeNewEden.Tama);
        news = details.News.All.ToDictionary(fact => fact.Label, fact => fact.Value);
        Assert.Equal("Caldari State · Rearguard\nContested: 45%", news[Strings.ValueWar]);
        Assert.Contains("Corruption 42", news[Strings.Insurgencies], StringComparison.Ordinal);
        app.Navigation.Select(FakeNewEden.Jita);
        Assert.Contains(details.News.All, fact => fact.Label == Strings.Incursions && fact.Value.Contains("influence 35%", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(7, "7")]
    [InlineData(999, "999")]
    [InlineData(1000, "1.0k")]
    [InlineData(9949, "9.9k")]
    [InlineData(9950, "10k")]
    [InlineData(123456, "123k")]
    [InlineData(999_600, "1M")]
    public void Numbers_fit_on_a_system(int number, string text)
    {
        Assert.Equal(text, WorldText.Short(number));
        Assert.InRange(text.Length, 1, 4);
    }

    [Fact]
    public void Everything_that_a_map_can_show_is_described_once()
    {
        _ = new TestApp();

        // Distances are only for overlays, where they cannot be chosen.
        Assert.Equal(Enum.GetValues<ValueKind>().Except([ValueKind.Distance]).Order(), ValueCalculator.Kinds.Select(kind => kind.Value).Order());
        Assert.Equal(Enum.GetValues<BackgroundKind>().Order(), ValueCalculator.Backgrounds.Select(background => background.Value).Order());
        Assert.Equal((ValueKind.Security, BackgroundKind.None), (ValueCalculator.Kinds[0].Value, ValueCalculator.Backgrounds[0].Value));
        Assert.All(ValueCalculator.Kinds, kind => Assert.False(string.IsNullOrEmpty(kind.Name) || string.IsNullOrEmpty(ValueCalculator.HintOf(kind.Value))));
        Assert.All(ValueCalculator.Backgrounds, background => Assert.False(string.IsNullOrEmpty(background.Name) || string.IsNullOrEmpty(ValueCalculator.HintOf(background.Value))));
    }

    [Fact]
    public void A_problem_with_the_values_is_reported_before_one_with_the_background()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(ValueKind.Upgrades, BackgroundKind.NpcChange));
        app.Time.Advance(1);
        Assert.Equal(Strings.ValueNoUpgrades, map.Problem);

        map.Value = map.ValueChoices[0];
        Assert.Equal(Strings.ValueNeedsHour, map.Problem);
    }

    private static MapViewModel Show(TestApp app, MapLook look)
    {
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == look.Value);
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == look.Background);
        return map;
    }
}
