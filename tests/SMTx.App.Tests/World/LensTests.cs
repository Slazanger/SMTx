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

public sealed class LensTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Theory]
    [InlineData(LensKind.Ratting, 30004759, "1.5k", null)]
    [InlineData(LensKind.Travel, 30000142, "2.0k", "Kills: 15")]
    [InlineData(LensKind.Travel, 30000144, "12k", null)]
    [InlineData(LensKind.Sovereignty, 30004759, "5.8", "EXMPL · 18:20")]
    [InlineData(LensKind.War, 30002813, "45", "Rearguard")]
    [InlineData(LensKind.Insurgency, 30002813, "42", "Suppression 10")]
    public void Each_subject_puts_its_value_on_the_systems(LensKind kind, int system, string text, string? extra)
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(kind));
        app.Time.Advance(5);

        Assert.Equal((kind, null), (map.Navigator.Lens.Kind, map.Problem));
        Assert.Equal((text, extra), Assert.Single(map.Navigator.Lens.Values, value => value.System == new SystemId(system)) is var found ? (found.Text, found.Extra) : default);
        Assert.DoesNotContain(map.Navigator.Lens.Values, value => value.Text == "0");
    }

    [Theory]
    [InlineData(GroundKind.Owner, 3)]
    [InlineData(GroundKind.Incursions, 2)]
    [InlineData(GroundKind.Occupier, 1)]
    public void The_ground_covers_the_systems_it_is_about(GroundKind kind, int systems)
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Security, kind));
        app.Time.Advance(1);
        Assert.Equal(systems, map.Navigator.Lens.Ground.Length);
        Assert.All(map.Navigator.Lens.Ground, mark => Assert.InRange(mark.Colour.Alpha, 1, 200));
    }

    [Fact]
    public void Constellations_get_the_total_and_for_sovereignty_the_owner_of_most_systems()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Travel));
        app.Time.Advance(1);
        var kimotoro = app.Maps.Data[FakeNewEden.Jita].Constellation;
        Assert.Equal("14k", Assert.Single(map.Navigator.Lens.Totals, total => total.Constellation == kimotoro).Text);

        map.Lens = map.LensChoices.Single(choice => choice.Value == LensKind.Sovereignty);
        app.Time.Advance(5);
        Assert.Contains(map.Navigator.Lens.Totals, total => total.Text == "EXMPL");
    }

    [Fact]
    public void Timers_start_and_end_without_any_news()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Security, GroundKind.Timers));
        app.Time.Advance(1);
        Assert.Equal(LensColours.Soon, ColourAt(FakeNewEden.Claimed));
        Assert.Equal(LensColours.Campaign, ColourAt(FakeNewEden.Next));

        app.Time.Advance(21 * 60);
        Assert.Equal(LensColours.Now, ColourAt(FakeNewEden.Claimed));

        // The timer has ended, although the server reports nothing new. Only the constellation of the fight is still coloured there.
        app.Time.Advance(4 * 3600);
        Assert.Equal(LensColours.Campaign, ColourAt(FakeNewEden.Claimed));

        SKColor ColourAt(SystemId system) => map.Navigator.Lens.Ground.Single(mark => mark.System == system).Colour.WithAlpha(255);
    }

    [Fact]
    public void Standings_need_a_signed_in_character()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Security, GroundKind.Standings));
        app.Time.Advance(1);
        Assert.Equal(Strings.LensNeedsSignIn, map.Problem);
        Assert.Empty(map.Navigator.Lens.Ground);

        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), new AllianceId(99000001)), [], [new Contact(99000002, -10)], []))], false);
        Assert.Null(map.Problem);
        Assert.Equal([LensColours.OfStanding(2), LensColours.OfStanding(-2)], new[] { FakeNewEden.Claimed, FakeNewEden.Next }.Select(system => map.Navigator.Lens.Ground.Single(mark => mark.System == system).Colour.WithAlpha(255)));
    }

    [Fact]
    public void An_owner_without_a_standing_is_not_marked_but_a_neutral_one_is()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Security, GroundKind.Standings));
        app.Time.Advance(1);
        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), null), [new Contact(99000002, 0)], [], []))], false);
        Assert.Null(map.Problem);
        var mark = Assert.Single(map.Navigator.Lens.Ground);
        Assert.Equal((FakeNewEden.Next, LensColours.OfStanding(0)), (mark.System, mark.Colour.WithAlpha(255)));
    }

    [Fact]
    public void Standings_can_be_the_colour_of_the_systems()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Standings));
        app.Time.Advance(1);
        Assert.Equal(Strings.LensNeedsSignIn, map.Problem);
        Assert.Empty(map.Navigator.Lens.Values);

        // The first owner is not a contact.
        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), null), [new Contact(99000002, 0)], [], []))], false);
        Assert.Null(map.Problem);
        var neutral = Assert.Single(map.Navigator.Lens.Values);
        Assert.Equal((FakeNewEden.Next, "", LensColours.OfStanding(0)), (neutral.System, neutral.Text, neutral.Colour));

        app.Situation.Take("Example", [new("Example", new Standings(new Affiliation(new(98000009), new AllianceId(99000001)), [], [new Contact(99000002, -7.5)], []))], false);
        app.Time.Advance(5);
        Assert.Equal([("", LensColours.OfStanding(2)), ("", LensColours.OfStanding(-2))], new[] { FakeNewEden.Claimed, FakeNewEden.Next }
            .Select(system => map.Navigator.Lens.Values.Single(value => value.System == system)).Select(value => (value.Text, value.Colour)));
        Assert.Equal("EXMPL", map.Navigator.Lens.Values.Single(value => value.System == FakeNewEden.Claimed).Extra);
        Assert.Empty(map.Navigator.Lens.Ground);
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
        Assert.Equal(LensColours.OfStanding(1), item.Edge);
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
        var map = Show(app, new MapLook(LensKind.Ratting, GroundKind.NpcChange));
        app.Time.Advance(1);
        Assert.Equal(Strings.LensNeedsHour, map.Problem);

        _web.Put("/universe/system_kills", """[{"system_id":30000142,"ship_kills":0,"pod_kills":0,"npc_kills":240}]""", HttpStatusCode.OK, $"Expires: {app.Time.GetUtcNow().AddHours(2):R}");
        app.Time.Advance(3700);
        Assert.Null(map.Problem);
        Assert.Equal([LensColours.More, LensColours.Fewer], new[] { FakeNewEden.Jita, FakeNewEden.Claimed }.Select(system => map.Navigator.Lens.Ground.Single(mark => mark.System == system).Colour.WithAlpha(255)));
        Assert.Equal("+200 in an hour", map.Navigator.Lens.Values.Single(value => value.System == FakeNewEden.Jita).Extra);
    }

    [Fact]
    public void Only_a_map_that_is_seen_asks_for_data()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Lens = map.LensChoices.Single(choice => choice.Value == LensKind.War);
        app.Time.Advance(10);
        Assert.Equal((0, Strings.LensWaiting), (_web.Count("/fw/systems"), map.Problem));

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
        var map = Show(app, new MapLook(LensKind.Sovereignty, GroundKind.Owner));
        app.Time.Advance(5);
        var before = map.Navigator.Lens;
        app.Time.Advance(301);
        Assert.True(_web.Count("/sovereignty/systems") > 1);
        Assert.Same(before, map.Navigator.Lens);
    }

    [Fact]
    public void Each_map_remembers_its_own_subject()
    {
        var app = new TestApp(web: _web);
        Show(app, new MapLook(LensKind.Travel, GroundKind.Owner));
        Assert.Equal(LensKind.Security, app.Panel<MapViewModel>("map-2").Lens.Value);
        app.Maps.SaveViews();
        Assert.Equal((LensKind.Travel, GroundKind.Owner), (app.Settings.Current.Map("map").Lens, app.Settings.Current.Map("map").Ground));

        var next = new TestApp(app.Settings.Current);
        Assert.Equal((LensKind.Travel, GroundKind.Owner), (next.Panel<MapViewModel>("map").Lens.Value, next.Panel<MapViewModel>("map").Ground.Value));
        Assert.Equal(Strings.LensNoInternet, next.Panel<MapViewModel>("map").Problem);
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
        Assert.Equal("Example Alliance\nCapital system", details.Facts.All.Single(fact => fact.Label == Strings.GroundOwner).Value);
        Assert.Equal("5.8\nStrategic 4, military 5, industrial 2", news[Strings.Defence]);
        Assert.Equal("18:20 to 21:30 (EVE time), in 20 min", news[Strings.Vulnerable]);
        Assert.Equal("Station freeport\nStarts in 1 d 1 h, at 19:30 (EVE time)", news[Strings.Campaign]);
        Assert.Equal(["0", "0", "0", "1,540"], details.Hour.Metrics.Select(metric => metric.Value));

        app.Navigation.Select(FakeNewEden.Tama);
        news = details.News.All.ToDictionary(fact => fact.Label, fact => fact.Value);
        Assert.Equal("Caldari State · Rearguard\nContested: 45%", news[Strings.LensWar]);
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
        Assert.Equal(Enum.GetValues<LensKind>().Except([LensKind.Distance]).Order(), Lenses.Kinds.Select(kind => kind.Value).Order());
        Assert.Equal(Enum.GetValues<GroundKind>().Order(), Lenses.Grounds.Select(ground => ground.Value).Order());
        Assert.Equal((LensKind.Security, GroundKind.None), (Lenses.Kinds[0].Value, Lenses.Grounds[0].Value));
        Assert.All(Lenses.Kinds, kind => Assert.False(string.IsNullOrEmpty(kind.Name) || string.IsNullOrEmpty(Lenses.HintOf(kind.Value))));
        Assert.All(Lenses.Grounds, ground => Assert.False(string.IsNullOrEmpty(ground.Name) || string.IsNullOrEmpty(Lenses.HintOf(ground.Value))));
    }

    [Fact]
    public void A_problem_with_the_values_is_told_before_one_with_the_ground()
    {
        var app = new TestApp(web: _web);
        var map = Show(app, new MapLook(LensKind.Upgrades, GroundKind.NpcChange));
        app.Time.Advance(1);
        Assert.Equal(Strings.LensNoUpgrades, map.Problem);

        map.Lens = map.LensChoices[0];
        Assert.Equal(Strings.LensNeedsHour, map.Problem);
    }

    private static MapViewModel Show(TestApp app, MapLook look)
    {
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Lens = map.LensChoices.Single(choice => choice.Value == look.Lens);
        map.Ground = map.GroundChoices.Single(choice => choice.Value == look.Ground);
        return map;
    }
}
