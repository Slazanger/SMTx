using SkiaSharp;
using SMTx.App.Details;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Options;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

public sealed class PanelTests
{
    private readonly TestApp _app = new();

    [Fact]
    public void Panels_are_made_once_and_only_maps_can_be_opened_twice()
    {
        var panels = _app.Shell.Panels;

        Assert.Same(panels.Find("map"), panels.Find("map"));
        Assert.Equal("Map 2", panels.Find("map-2")?.Name);
        Assert.Null(panels.Find("details-2"));
        Assert.Null(panels.Find("map-1"));
        Assert.Null(panels.Find("unknown"));
        Assert.Equal("map-3", PanelSet.NextId("map", new HashSet<string> { "map", "map-2" }));
    }

    [Fact]
    public void Panels_that_need_what_the_device_lacks_are_left_out()
    {
        PanelInfo logs = new("logs", () => "Logs", "", id => throw new InvalidOperationException(id), Capabilities.ClientLogs);

        Assert.Empty(new PanelSet([logs], Capabilities.None).Available);
        Assert.Single(new PanelSet([logs], Capabilities.ClientLogs).Available);
    }

    [Fact]
    public void Selecting_on_one_map_selects_everywhere()
    {
        var details = _app.Panel<DetailsViewModel>("details");
        var (first, second) = (_app.Panel<MapViewModel>("map"), _app.Panel<MapViewModel>("map-2"));
        Assert.False(details.HasSystem);

        first.Navigator.Select(TestApp.Jita);

        Assert.Equal(TestApp.Jita, second.Navigator.Selected);
        Assert.Equal("Jita", details.Name);
        Assert.Null(details.OtherName);
        string[] stations = [.. details.Facts.Stations.Select(station => station.Name)];
        Assert.Equal(_app.Maps.Data[TestApp.Jita].NpcStations, stations.Length);
        Assert.Contains("Jita IV - Moon 4 - Caldari Navy Assembly Plant", stations);
        Assert.StartsWith("Cloning · Repair Facilities · Factory", details.Facts.Stations.First(station => station.Name.EndsWith("Navy Assembly Plant", StringComparison.Ordinal)).Services, StringComparison.Ordinal);
        Assert.Contains(details.Facts.All, fact => fact.Label == Strings.MarketHub && fact.Value.StartsWith("Jita IV", StringComparison.Ordinal));
        Assert.Equal(7, details.Facts.Neighbours.Count);
        Assert.Equal("Lonetrek", details.Facts.Neighbours.Single(n => n.Name == "Sobaseki").Region);
    }

    [Fact]
    public void Every_system_can_be_shown_in_the_details()
    {
        var details = _app.Panel<DetailsViewModel>("details");
        foreach (var system in _app.Maps.Scene.Systems)
        {
            _app.Navigation.Select(system.Id);
            Assert.All(details.Facts.All, fact => Assert.False(string.IsNullOrWhiteSpace(fact.Value), $"{system.Name}: {fact.Label}"));
        }
    }

    [Fact]
    public async Task The_actions_copy_and_open_what_they_say()
    {
        var actions = _app.Panel<MapViewModel>("map").Actions;
        Assert.False(actions.CopyNameCommand.CanExecute(null));
        _app.Navigation.Select(TestApp.Jita);

        await actions.CopyNameCommand.ExecuteAsync(null);
        Assert.Equal("Jita", _app.Services.Copied);
        await actions.CopyInGameLinkCommand.ExecuteAsync(null);
        Assert.Equal("<url=showinfo:5//30000142>Jita</url>", _app.Services.Copied);
        await actions.OpenZKillboardCommand.ExecuteAsync(null);
        Assert.Equal("https://zkillboard.com/system/30000142/", _app.Services.Opened?.AbsoluteUri);
        Assert.Null(_app.Shell.Notice);

        _app.Services.CanCopy = false;
        await actions.CopyNameCommand.ExecuteAsync(null);
        Assert.Contains("Jita", _app.Shell.Notice, StringComparison.Ordinal);

        _app.Services.CanOpen = false;
        await actions.OpenDotlanCommand.ExecuteAsync(null);
        Assert.Contains("https://evemaps.dotlan.net/map/The_Forge/Jita", _app.Shell.Notice, StringComparison.Ordinal);
    }

    [Fact]
    public void Requests_go_to_the_map_that_was_used_last()
    {
        var (first, second) = (_app.Panel<MapViewModel>("map"), _app.Panel<MapViewModel>("map-2"));
        first.Navigator.Resize(new SKSize(800, 600));
        second.Navigator.Resize(new SKSize(800, 600));
        var before = first.Navigator.Camera;
        string? shown = null;
        _app.Navigation.PanelRequested += id => shown = id;

        second.Activate();
        _app.Navigation.ShowSystem(TestApp.Jita);
        second.Navigator.Advance(TimeSpan.Zero);
        second.Navigator.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal("map-2", shown);
        Assert.Equal(before, first.Navigator.Camera);
        var layout = second.Navigator.Geometry.Layout;
        Assert.Equal(layout.Points[_app.Maps.Scene.IndexOf(TestApp.Jita)], second.Navigator.Camera.Centre);
    }

    [Fact]
    public void Show_in_universe_centres_the_system_from_afar_and_the_region_is_named_only_when_close()
    {
        var map = _app.Panel<MapViewModel>("map").Navigator;
        map.Resize(new SKSize(800, 600));
        float whole = map.Camera.Scale;
        Assert.Null(map.RegionInView);

        _app.Navigation.ShowInUniverse(TestApp.Jita);
        Finish();
        Assert.Equal(map.Geometry.Layout.Points[_app.Maps.Scene.IndexOf(TestApp.Jita)], map.Camera.Centre);
        Assert.Equal(whole * 3, map.Camera.Scale, 3);
        Assert.Equal(TestApp.Jita, map.Selected);

        _app.Navigation.ShowSystem(TestApp.Jita);
        Finish();
        Assert.Equal(new RegionId(10000002), map.RegionInView);

        void Finish()
        {
            map.Advance(TimeSpan.Zero);
            map.Advance(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void A_map_that_was_never_shown_goes_where_it_was_asked_to_once_it_has_a_size()
    {
        var map = _app.Panel<MapViewModel>("map").Navigator;

        _app.Navigation.ShowRegion(new RegionId(10000002));
        map.Resize(new SKSize(800, 600));

        Assert.Equal(DetailLevel.Region, map.Level);
    }

    [Fact]
    public void Find_goes_to_places_and_runs_commands()
    {
        var find = _app.Shell.Find;
        find.OpenCommand.Execute(null);
        Assert.True(find.IsOpen);
        Assert.All(find.Results, result => Assert.Equal(Strings.KindCommand, result.Detail));

        find.Text = "jita";
        find.RunCommand.Execute(null);
        Assert.Equal((false, TestApp.Jita), (find.IsOpen, _app.Navigation.Selected!.Value));

        find.Text = "geographic";
        find.RunCommand.Execute(null);
        Assert.True(_app.Panel<MapViewModel>("map").IsGeographic);

        find.Text = "zzzz";
        Assert.True(find.HasNoResults);
        find.RunCommand.Execute(null);
        find.Move(1);
        Assert.Null(find.Chosen);
    }

    [Fact]
    public void Region_boxes_do_not_overlap_and_stay_inside()
    {
        var boxes = RegionsLayout.Place(_app.Maps.Data);

        Assert.Equal(67, boxes.Count);
        Assert.All(boxes, box => Assert.True(box is { X: >= 0, Y: >= 0 } && box.X <= RegionsLayout.Width - RegionsLayout.BoxWidth && box.Y <= RegionsLayout.Height - RegionsLayout.BoxHeight));
        foreach (var a in boxes)
        {
            Assert.DoesNotContain(boxes, b => a != b && Math.Abs(a.X - b.X) < RegionsLayout.BoxWidth && Math.Abs(a.Y - b.Y) < RegionsLayout.BoxHeight);
        }
    }

    [Fact]
    public void Pointing_to_a_region_picks_out_its_neighbours()
    {
        var regions = _app.Panel<RegionsViewModel>("regions");
        var forge = regions.Items.Single(item => item.Name == "The Forge");

        regions.PointTo(forge);
        Assert.True(regions.Items.Single(item => item.Name == "Lonetrek").IsLinked);
        Assert.False(forge.IsLinked);
        Assert.False(regions.Items.Single(item => item.Name == "Delve").IsLinked);
        regions.PointTo(null);
        Assert.DoesNotContain(regions.Items, item => item.IsLinked);

        _app.Navigation.Select(TestApp.Jita);
        Assert.Equal([forge], regions.Items.Where(item => item.IsCurrent));
    }

    [Fact]
    public async Task Options_reach_the_map_and_built_in_colours_stay_as_they_are()
    {
        var colours = _app.Options<AppearanceOptionsViewModel>("colours");
        var map = _app.Panel<MapViewModel>("map");

        _app.Options<MapOptionsViewModel>("map").Markers.Single(marker => marker.Name == Strings.MarkerIce).IsOn = false;
        await _app.Maps.ApplyAsync(NameLanguage.English);
        Assert.DoesNotContain(map.Navigator.Geometry.Icons, icons => icons.Contains(MarkerIcon.IceBelt));

        var gate = colours.Colours.Single(colour => colour.Name == Strings.ColourGate);
        gate.Value = Avalonia.Media.Colors.Red;
        Assert.Equal(AppThemes.All[0].MapColours, colours.Scheme.Theme);

        colours.CopySchemeCommand.Execute(null);
        gate.Value = Avalonia.Media.Colors.Red;
        colours.SchemeName = " Night ";
        await _app.Maps.ApplyAsync(NameLanguage.English);
        Assert.Equal(SKColors.Red, map.Theme.Gate);
        Assert.Equal("Night", colours.Schemes[^1].Name);

        colours.DeleteSchemeCommand.Execute(null);
        await _app.Maps.ApplyAsync(NameLanguage.English);
        Assert.Equal(AppThemes.All[0].MapColours, map.Theme);
    }

    [Fact]
    public void Each_map_panel_keeps_its_own_layout_and_place()
    {
        var first = _app.Panel<MapViewModel>("map");
        first.Navigator.Resize(new SKSize(800, 600));
        first.IsGeographic = true;
        first.Navigator.ShowRegion(new RegionId(10000002), animate: false);

        _app.Maps.SaveViews();
        var again = new TestApp(_app.Settings.Current);

        var map = again.Panel<MapViewModel>("map");
        map.Navigator.Resize(new SKSize(800, 600));
        Assert.True(map.IsGeographic);
        Assert.Equal(first.Navigator.Camera, map.Navigator.Camera);
        Assert.True(again.Panel<MapViewModel>("map-2").IsSchematic);
    }

    [Fact]
    public void Only_the_docking_layout_knows_the_docking_library()
    {
        string app = Path.Combine(ProjectFile.FindRoot(), "src", "SMTx.App");
        var users = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && File.ReadAllText(file).Contains("using Dock.", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(Path.GetDirectoryName(file)));

        Assert.Equal(["Docking"], users.Distinct());
    }
}
