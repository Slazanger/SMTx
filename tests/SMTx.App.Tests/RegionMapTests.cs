using Avalonia.Headless.XUnit;
using SkiaSharp;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Travel;
using SMTx.Core.Maps;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

public sealed class RegionMapTests
{
    private static readonly RegionId TheForge = new(10000002), Domain = new(10000043), Delve = new(10000060);
    private static readonly SystemId Amarr = new(30002187);
    private readonly TestApp _app = new();

    [Fact]
    public void A_map_shows_one_region_and_the_whole_map_again()
    {
        var map = Open(_app, TheForge);
        var all = map.RegionChoices;

        Assert.Equal((67 + 2, Strings.WholeMap, Strings.Frontlines), (all.Count, all[0].Name, all[1].Name));
        Assert.Equal(("The Forge", false, Strings.ShowRegion), (map.OnlyRegion.Name, map.IsWhole, map.ShowAllText));
        Assert.True(map.Navigator.Scene.IndexOf(TestApp.Jita) >= 0);
        Assert.Equal(-1, map.Navigator.Scene.IndexOf(Amarr));
        Assert.True(_app.Panel<MapViewModel>("map-2").IsWhole);

        map.OnlyRegion = all[0];
        Assert.Same(_app.Maps.Scene, map.Navigator.Scene);
        Assert.Equal((true, TheForge), (map.IsWhole, map.Navigator.RegionInView));
    }

    [Fact]
    public void A_region_is_always_schematic_and_the_whole_map_keeps_its_layout()
    {
        var map = _app.Panel<MapViewModel>("map");
        map.IsGeographic = true;
        Open(_app, TheForge);
        Assert.True(map.IsSchematic);
        map.IsGeographic = true;
        Assert.True(map.IsSchematic);
        Assert.False(Offers(Strings.UseGeographic));

        _app.Maps.SaveViews();
        var again = new TestApp(_app.Settings.Current).Panel<MapViewModel>("map");
        Assert.Equal((true, map.Navigator.Camera), (again.IsSchematic, again.Navigator.Camera));
        again.OnlyRegion = again.RegionChoices[0];
        Assert.True(again.IsGeographic);

        _app.Shell.Find.Text = Strings.ShowAll;
        _app.Shell.Find.RunCommand.Execute(null);
        Assert.Equal((true, true), (map.IsWhole, map.IsGeographic));
        Assert.True(Offers(Strings.UseGeographic));

        bool Offers(string command)
        {
            _app.Shell.Find.OpenCommand.Execute(null);
            return _app.Shell.Find.Results.Any(result => result.Name == command);
        }
    }

    [Fact]
    public void Requests_change_the_region_only_if_they_have_to()
    {
        var map = Open(_app, TheForge);
        int beyond = Enumerable.Range(0, map.Navigator.Scene.Systems.Length).First(map.Navigator.Scene.IsOutside);

        _app.Navigation.ShowSystem(map.Navigator.Scene.Systems[beyond].Id);
        Assert.Equal(TheForge, map.OnlyRegion.Value.Region);
        _app.Navigation.ShowSystem(Amarr);
        Assert.Equal((Domain, Amarr), (map.OnlyRegion.Value.Region, map.Navigator.Selected));
        _app.Navigation.ShowRegion(Delve);
        Assert.Equal(Delve, map.OnlyRegion.Value.Region);
        _app.Navigation.ShowConstellation(_app.Maps.Data[TestApp.Jita].Constellation);
        Assert.Equal(TheForge, map.OnlyRegion.Value.Region);
        _app.Navigation.ShowInUniverse(Amarr);
        Assert.True(map.IsWhole);
    }

    [Fact]
    public void A_system_beyond_leads_to_its_region_and_others_do_not()
    {
        var map = Open(_app, TheForge);
        var scene = map.Navigator.Scene;
        map.OpenNeighbour(-1);
        map.OpenNeighbour(scene.IndexOf(TestApp.Jita));
        Assert.Same(scene, map.Navigator.Scene);

        int index = Enumerable.Range(0, scene.Systems.Length).First(scene.IsOutside);
        var beyond = scene.Systems[index];
        map.OpenNeighbour(index);
        Assert.Equal((beyond.Region, beyond.Id), (map.OnlyRegion.Value.Region, map.Navigator.Selected));
    }

    [Fact]
    public async Task The_region_is_kept_for_the_next_start_and_when_options_change()
    {
        var map = Open(_app, TheForge);
        _app.Settings.Change(s => s with { Layers = s.Layers with { Markers = SystemMarkers.None } });
        await _app.Maps.ApplyAsync(NameLanguage.English);
        Assert.Equal(TheForge, map.OnlyRegion.Value.Region);
        Assert.All(map.Navigator.Geometry.Icons, Assert.Empty);

        _app.Maps.SaveViews();
        var again = new TestApp(_app.Settings.Current).Panel<MapViewModel>("map");
        Assert.Equal((TheForge, map.Navigator.Camera), (again.OnlyRegion.Value.Region, again.Navigator.Camera));

        // For example from a newer version, or a region that nobody can visit.
        Assert.True(new TestApp(new AppSettings().WithMap("map", new SavedMap(LayoutKind.Schematic, Region: 5))).Panel<MapViewModel>("map").IsWhole);
    }

    [AvaloniaFact]
    public void Following_a_character_goes_on_to_their_region()
    {
        using var session = new LiveSession();
        var map = Open(session.App, TheForge);
        map.IsFollowing = true;

        session.Windows.Now = session.Windows.Now with { Focused = FakeLogs.Other };
        session.App.Time.Advance(1.1);

        Assert.Equal((Domain, true, Amarr), (map.OnlyRegion.Value.Region, map.IsFollowing, map.Navigator.Selected));
    }

    [Fact]
    public void Bridges_out_of_the_region_have_their_end_on_the_map()
    {
        var map = Open(_app, TheForge);
        var camera = map.Navigator.Camera;
        _app.Settings.Change(s => s with { Travel = new TravelSettings(Network: [new SavedBridge(TestApp.Jita.Value, Amarr.Value)]) });

        int amarr = map.Navigator.Scene.IndexOf(Amarr);
        Assert.True(amarr >= 0 && map.Navigator.Scene.IsOutside(amarr));
        Assert.Equal((TheForge, camera), (map.OnlyRegion.Value.Region, map.Navigator.Camera));
    }

    private static MapViewModel Open(TestApp app, RegionId region)
    {
        var map = app.Panel<MapViewModel>("map");
        map.Navigator.Resize(new SKSize(1280, 800));
        map.OnlyRegion = map.RegionChoices.Single(choice => choice.Value.Region == region);
        return map;
    }
}
