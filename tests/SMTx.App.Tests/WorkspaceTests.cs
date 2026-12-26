using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.Workspaces;
using SMTx.App.World;
using SMTx.Map;
using SkiaSharp;

namespace SMTx.App.Tests;

public sealed class WorkspaceTests
{
    [Fact]
    public void A_workspace_changes_panels_layers_and_maps_but_not_the_place_or_other_settings()
    {
        var app = new TestApp(new AppSettings(TextSize: 1.5f, TrueSecurity: false, Travel: new TravelSettings(Zarzakh: true, AnimateRoute: false)));
        var map = app.Panel<MapViewModel>("map");
        map.Navigator.Resize(new SKSize(800, 600));
        map.Navigator.ShowRegion(new(10000002), animate: false);
        var camera = map.Navigator.Camera;
        var told = new List<string?>();
        map.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        Assert.Equal(WorkspaceKind.Custom, app.Shell.Workspaces.Current.Kind);

        Pick(app, WorkspaceKind.Sovereignty);

        Assert.Equal((LensKind.Sovereignty, GroundKind.Timers), (map.Lens.Value, map.Ground.Value));
        Assert.Contains(nameof(MapViewModel.Lens), told);
        var now = app.Settings.Current;
        Assert.Equal((SystemMarkers.None, false, true), (now.Markers, now.Travel!.ShowHoles, now.Travel.ShowBridges));
        Assert.Contains("sovereignty", PanelsOf(now.Layout!.Main));
        Assert.Equal((1.5f, false, true, false), (now.TextSize, now.TrueSecurity, now.Travel.Zarzakh, now.Travel.AnimateRoute));
        Assert.Equal(camera, map.Navigator.Camera);
    }

    [Fact]
    public void The_own_workspace_comes_back_also_after_a_restart()
    {
        string folder = Directory.CreateTempSubdirectory("smtx-workspaces").FullName;
        try
        {
            var mine = new SavedLayout(new SavedArea(AreaKind.Tabs, Panels: ["map"], Front: "map", IsMain: true));
            var app = new TestApp(new AppSettings(Markers: SystemMarkers.IceBelts, Layout: mine));
            Choose(app, "map", LensKind.War);
            Choose(app, "map-2", LensKind.Ratting);
            Pick(app, WorkspaceKind.Hunt);
            Pick(app, WorkspaceKind.Explore);

            using (var file = new SettingsService(folder, TimeProvider.System))
            {
                file.Change(_ => app.Settings.Current);
            }

            using var read = new SettingsService(folder, TimeProvider.System);
            Assert.Null(read.LoadProblem);
            var again = new TestApp(read.Current);
            Assert.Equal(WorkspaceKind.Explore, again.Shell.Workspaces.Current.Kind);
            Assert.Equal(LensKind.Security, again.Panel<MapViewModel>("map").Lens.Value);

            Pick(again, WorkspaceKind.Custom);
            Assert.Equal((SystemMarkers.IceBelts, LensKind.War), (again.Settings.Current.Markers, again.Panel<MapViewModel>("map").Lens.Value));
            Assert.Equal(LensKind.Ratting, again.Panel<MapViewModel>("map-2").Lens.Value);
            Assert.Equal(["map"], PanelsOf(again.Settings.Current.Layout!.Main));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Changing_a_layer_or_a_map_makes_what_is_shown_the_own_workspace_and_leaves_the_preset_alone()
    {
        var app = new TestApp(new AppSettings(Markers: SystemMarkers.IceBelts));
        bool told = false;
        app.Shell.Workspaces.PropertyChanged += (_, _) => told = true;
        Pick(app, WorkspaceKind.Travel);
        told = false;

        app.Travel.Routes.ChangeSettings(s => s with { ShowBridges = false });

        Assert.True(told);
        Assert.Equal(WorkspaceKind.Custom, app.Shell.Workspaces.Current.Kind);
        Assert.Equal(LensKind.Travel, app.Panel<MapViewModel>("map").Lens.Value);

        Pick(app, WorkspaceKind.Travel);
        Assert.True(app.Settings.Current.Travel!.ShowBridges);
        Choose(app, "map", LensKind.War);
        Assert.Equal(WorkspaceKind.Custom, app.Shell.Workspaces.Current.Kind);

        Pick(app, WorkspaceKind.Travel);
        Assert.Equal(LensKind.Travel, app.Panel<MapViewModel>("map").Lens.Value);
        Pick(app, WorkspaceKind.Custom);
        Assert.Equal((LensKind.War, SystemMarkers.PointsOfInterest), (app.Panel<MapViewModel>("map").Lens.Value, app.Settings.Current.Markers));
    }

    [Fact]
    public void What_does_not_belong_to_a_workspace_can_change_in_any()
    {
        var app = new TestApp();
        Pick(app, WorkspaceKind.Hunt);

        app.Settings.Change(s => s with { TextSize = 1.5f, Live = s.Live! with { FreshSeconds = 60 }, Fleet = s.Fleet! with { Ships = true } });
        app.Travel.Routes.ChangeSettings(s => s with { Zarzakh = true });
        app.Maps.SaveViews();

        Assert.Equal(WorkspaceKind.Hunt, app.Shell.Workspaces.Current.Kind);
    }

    [Fact]
    public void Options_that_are_open_follow_the_workspace()
    {
        var app = new TestApp();
        var options = app.Options<MapOptionsViewModel>("map");
        var ice = options.Markers[^1];
        Assert.True(ice.IsOn);
        bool told = false;
        ice.PropertyChanged += (_, _) => told = true;

        Pick(app, WorkspaceKind.Intel);

        Assert.True(told);
        Assert.False(ice.IsOn);
    }

    [Fact]
    public void The_find_box_offers_the_other_workspaces()
    {
        var app = new TestApp();
        app.Shell.Find.OpenCommand.Execute(null);
        app.Shell.Find.Text = "workspace: hunt";
        app.Shell.Find.RunCommand.Execute(null);

        Assert.Equal(WorkspaceKind.Hunt, app.Settings.Current.Workspace);
    }

    [Theory]
    [InlineData(WorkspaceKind.Explore)]
    [InlineData(WorkspaceKind.Hunt)]
    [InlineData(WorkspaceKind.Intel)]
    [InlineData(WorkspaceKind.Sovereignty)]
    [InlineData(WorkspaceKind.Travel)]
    public void Presets_only_name_panels_that_exist(WorkspaceKind kind)
    {
        var app = new TestApp(platform: new Platform(Device: Capabilities.ClientLogs));
        string[] ids = [.. PanelsOf(WorkspacePresets.Of(kind).Layout!.Main)];

        Assert.Equal(ids.Distinct(), ids);
        Assert.All(ids, id => Assert.NotNull(app.Shell.Panels.Find(id)));
    }

    private static void Pick(TestApp app, WorkspaceKind kind) => app.Shell.Workspaces.Current = app.Shell.Workspaces.Choices.Single(choice => choice.Kind == kind);

    private static void Choose(TestApp app, string map, LensKind lens) => app.Panel<MapViewModel>(map).Lens = Lenses.Kinds.Single(kind => kind.Value == lens);

    private static IEnumerable<string> PanelsOf(SavedArea area) => [.. area.Panels ?? [], .. (area.Areas ?? []).SelectMany(PanelsOf)];
}
