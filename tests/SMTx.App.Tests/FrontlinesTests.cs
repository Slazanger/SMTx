using Avalonia.Headless.XUnit;
using SkiaSharp;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

public sealed class FrontlinesTests
{
    private static readonly SystemId Amamake = new(30002537), Amarr = new(30002187);
    private static readonly MapLook War = new(ValueKind.War, BackgroundKind.Occupier);
    private readonly TestApp _app = new(web: FakeNewEden.Make());

    [Fact]
    public void The_two_wars_are_one_choice_with_a_switch()
    {
        var map = Open(_app);
        Assert.Equal((Strings.Frontlines, Strings.WarzoneMinmatar, false, true, Strings.ShowWarzone), (map.OnlyRegion.Name, map.TabName, map.IsWhole, map.IsMinmatarWar, map.ShowAllText));

        map.IsCaldariWar = true;
        Assert.Equal((Strings.Frontlines, Strings.WarzoneCaldari, false, true), (map.OnlyRegion.Name, map.TabName, map.IsMinmatarWar, map.IsCaldariWar));
        Assert.True(map.Navigator.Scene.IndexOf(FakeNewEden.Tama) >= 0);

        // Values sent by the box and the buttons while they are being updated are ignored.
        map.IsMinmatarWar = false;
        map.OnlyRegion = map.RegionChoices.Single(choice => choice.Name == Strings.Frontlines);
        Assert.True(map.IsCaldariWar);

        map.OnlyRegion = map.RegionChoices[0];
        map.IsMinmatarWar = true;
        Assert.Equal((true, false), (map.IsWhole, map.IsFrontlines));
    }

    [Fact]
    public void It_shows_the_state_of_the_war_and_the_map_gets_its_own_look_back()
    {
        var map = _app.Panel<MapViewModel>("map");
        map.Appear(true);
        var before = new MapLook(ValueKind.Ratting, BackgroundKind.Owner);
        _app.Maps.SetLook("map", before);

        Open(_app);
        map.IsCaldariWar = true;
        _app.Time.Advance(5);
        Assert.Equal((War, ValueKind.War), (_app.Maps.LookOf("map"), map.Value.Value));
        Assert.Equal("45", Assert.Single(map.Navigator.MapValues.Values).Text);
        Assert.Equal(FakeNewEden.Tama, Assert.Single(map.Navigator.MapValues.Background).System);
        Assert.Equal("Caldari State: 1", map.WarControl);
        Assert.Equal(before, _app.Maps.Looks["map"]);

        map.OnlyRegion = map.RegionChoices[0];
        Assert.Equal((before, ValueKind.Ratting, null), (_app.Maps.LookOf("map"), map.Value.Value, map.WarControl));
    }

    [Fact]
    public void Another_look_in_a_warzone_stays_there_and_the_war_is_kept_for_the_next_start()
    {
        var map = Open(_app);
        map.IsCaldariWar = true;
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Travel);

        _app.Maps.SaveViews();
        var app = new TestApp(_app.Settings.Current);
        var again = app.Panel<MapViewModel>("map");
        Assert.Equal((true, map.Navigator.Camera, War with { Value = ValueKind.Travel }), (again.IsCaldariWar, again.Navigator.Camera, app.Maps.LookOf("map")));
        again.OnlyRegion = again.RegionChoices[0];
        Assert.Equal(default, app.Maps.LookOf("map"));
    }

    [Fact]
    public void Requests_leave_the_warzone_only_if_they_have_to()
    {
        var map = Open(_app);
        _app.Navigation.ShowSystem(Amamake);
        Assert.Equal((true, Amamake), (map.IsMinmatarWar, map.Navigator.Selected));
        _app.Navigation.ShowConstellation(_app.Maps.Data[Amamake].Constellation);
        Assert.True(map.IsMinmatarWar);
        _app.Navigation.ShowSystem(FakeNewEden.Tama);
        Assert.True(map.IsCaldariWar);
        _app.Navigation.ShowSystem(Amarr);
        Assert.Equal(_app.Maps.Data[Amarr].Region, map.OnlyRegion.Value.Region);
    }

    [Fact]
    public void A_system_beyond_leads_to_its_region()
    {
        var map = Open(_app);
        var scene = map.Navigator.Scene;
        int index = Enumerable.Range(0, scene.Systems.Length).First(scene.IsOutside);
        map.OpenNeighbour(scene.IndexOf(Amamake));
        Assert.Same(scene, map.Navigator.Scene);

        map.OpenNeighbour(index);
        Assert.False(map.IsMinmatarWar);
        Assert.Equal(scene.Systems[index].Id, map.Navigator.Selected);
        Assert.True(map.Navigator.Scene.IndexOf(scene.Systems[index].Id) >= 0);
    }

    [Fact]
    public async Task The_war_stays_when_options_change()
    {
        var map = Open(_app);
        _app.Settings.Change(s => s with { Layers = s.Layers with { Markers = SystemMarkers.None } });
        await _app.Maps.ApplyAsync(NameLanguage.English);
        Assert.True(map.IsMinmatarWar);
        Assert.All(map.Navigator.Geometry.Icons, Assert.Empty);
    }

    [Fact]
    public void Both_wars_can_be_searched_for()
    {
        var map = _app.Panel<MapViewModel>("map");
        _app.Shell.Find.Text = Strings.WarzoneCaldari;
        _app.Shell.Find.RunCommand.Execute(null);
        Assert.True(map.IsCaldariWar);
        _app.Shell.Find.OpenCommand.Execute(null);
        Assert.DoesNotContain(_app.Shell.Find.Results, result => result.Name == Strings.UseGeographic);
    }

    [AvaloniaFact]
    public void Following_a_character_goes_on_to_where_they_are()
    {
        using var session = new LiveSession();
        var map = Open(session.App);
        map.IsFollowing = true;

        session.Windows.Now = session.Windows.Now with { Focused = FakeLogs.Other };
        session.App.Time.Advance(1.1);

        Assert.Equal((session.App.Maps.Data[Amarr].Region, true, Amarr), (map.OnlyRegion.Value.Region!.Value, map.IsFollowing, map.Navigator.Selected));
    }

    private static MapViewModel Open(TestApp app)
    {
        var map = app.Panel<MapViewModel>("map");
        map.Navigator.Resize(new SKSize(1280, 800));
        map.OnlyRegion = map.RegionChoices.Single(choice => choice.Name == Strings.Frontlines);
        return map;
    }
}
