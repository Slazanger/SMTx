using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Panels;
using SMTx.App.Resources;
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
        Assert.Equal(WorkspaceIds.Custom, app.Shell.Workspaces.Current.Id);

        Pick(app, WorkspaceIds.Strategic);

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
            Pick(app, WorkspaceIds.Hunt);
            Pick(app, WorkspaceIds.Explore);

            using (var file = new SettingsService(folder, TimeProvider.System))
            {
                file.Change(_ => app.Settings.Current);
            }

            using var read = new SettingsService(folder, TimeProvider.System);
            Assert.Null(read.LoadProblem);
            var again = new TestApp(read.Current);
            Assert.Equal(WorkspaceIds.Explore, again.Shell.Workspaces.Current.Id);
            Assert.Equal(LensKind.Security, again.Panel<MapViewModel>("map").Lens.Value);

            Pick(again, WorkspaceIds.Custom);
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
        Pick(app, WorkspaceIds.Travel);
        told = false;

        app.Travel.Routes.ChangeSettings(s => s with { ShowBridges = false });

        Assert.True(told);
        Assert.Equal(WorkspaceIds.Custom, app.Shell.Workspaces.Current.Id);
        Assert.Equal(LensKind.Travel, app.Panel<MapViewModel>("map").Lens.Value);

        Pick(app, WorkspaceIds.Travel);
        Assert.True(app.Settings.Current.Travel!.ShowBridges);
        Choose(app, "map", LensKind.War);
        Assert.Equal(WorkspaceIds.Custom, app.Shell.Workspaces.Current.Id);

        Pick(app, WorkspaceIds.Travel);
        Assert.Equal(LensKind.Travel, app.Panel<MapViewModel>("map").Lens.Value);
        Pick(app, WorkspaceIds.Custom);
        Assert.Equal((LensKind.War, SystemMarkers.PointsOfInterest), (app.Panel<MapViewModel>("map").Lens.Value, app.Settings.Current.Markers));
    }

    [Fact]
    public void What_does_not_belong_to_a_workspace_can_change_in_any()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Hunt);

        app.Settings.Change(s => s with { TextSize = 1.5f, Live = s.Live! with { FreshSeconds = 60 }, Fleet = s.Fleet! with { Ships = true } });
        app.Travel.Routes.ChangeSettings(s => s with { Zarzakh = true });
        app.Maps.SaveViews();

        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);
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

        Pick(app, WorkspaceIds.Intel);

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

        Assert.Equal(WorkspaceIds.Hunt, app.Settings.Current.Workspace);
    }

    [Fact]
    public void Editing_the_workspace_in_use_changes_the_screen_and_stays_in_it()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Hunt);
        var page = Page(app);
        Assert.Equal(WorkspaceIds.Hunt, page.Selected.Id);
        int loaded = 0;
        app.Shell.LayoutLoadRequested += () => loaded++;

        page.Layers.Single(layer => layer.Name == Strings.MarkerIce).IsOn = true;
        page.Maps.Single().Lens = Lenses.Kinds.Single(kind => kind.Value == LensKind.War);
        Assert.Equal(0, loaded);
        page.Panels.Single(panel => panel.Id == "jumps").IsOn = true;
        page.Panels.Single(panel => panel.Id == "kills").IsOn = false;

        Assert.Equal(2, loaded);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);
        Assert.True(page.IsChanged);
        Assert.True(app.Settings.Current.Markers.HasFlag(SystemMarkers.IceBelts));
        Assert.Equal(LensKind.War, app.Panel<MapViewModel>("map").Lens.Value);

        Pick(app, WorkspaceIds.Travel);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Equal(LensKind.War, app.Panel<MapViewModel>("map").Lens.Value);
        Assert.Contains("jumps", app.Settings.Current.Layout!.Panels);
        Assert.DoesNotContain("kills", app.Settings.Current.Layout.Panels);

        page.ResetCommand.Execute(null);
        Assert.False(page.IsChanged);
        Assert.Equal(LensKind.Intel, app.Panel<MapViewModel>("map").Lens.Value);
        Assert.False(app.Settings.Current.Markers.HasFlag(SystemMarkers.IceBelts));
        Assert.Contains("kills", app.Settings.Current.Layout!.Panels);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);
    }

    [Fact]
    public void Editing_another_workspace_leaves_the_screen_alone()
    {
        var app = new TestApp();
        var page = Page(app);
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Travel);
        var before = app.Settings.Current;

        page.Layers.Single(layer => layer.Name == Strings.BridgesTitle).IsOn = false;
        page.Panels.Single(panel => panel.Id == "route").IsOn = false;

        Assert.Equal(before, app.Settings.Current with { Workspaces = null });
        Assert.False(page.Layers.Single(layer => layer.Name == Strings.BridgesTitle).IsOn);
        Pick(app, WorkspaceIds.Travel);
        Assert.False(app.Settings.Current.Travel!.ShowBridges);

        // Custom, while it waits.
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Custom);
        page.Layers.Single(layer => layer.Name == Strings.MarkerIce).IsOn = false;
        Pick(app, WorkspaceIds.Custom);
        Assert.False(app.Settings.Current.Markers.HasFlag(SystemMarkers.IceBelts));
        Assert.True(app.Settings.Current.Markers.HasFlag(SystemMarkers.BlueStars));
        Assert.True(app.Settings.Current.Travel!.ShowBridges);
    }

    [Fact]
    public void Workspaces_can_be_added_named_and_deleted_and_are_still_there_after_a_restart()
    {
        string folder = Directory.CreateTempSubdirectory("smtx-workspaces").FullName;
        try
        {
            var app = new TestApp(new AppSettings(Markers: SystemMarkers.IceBelts));
            var page = Page(app);
            page.CopyCommand.Execute(null);

            // The copy of what is on the screen is in use, and Custom is kept.
            string id = page.Selected.Id;
            Assert.True(page.IsOwn);
            Assert.Equal((id, Strings.WorkspaceNewName), (app.Shell.Workspaces.Current.Id, page.Name));
            page.Name = "  Roams ";
            Assert.Equal("Roams", app.Shell.Workspaces.Current.Name);
            page.Name = " ";
            Assert.Equal("Roams", page.Name);
            page.Name = "hunt";
            Assert.Equal("hunt 2", page.Name);
            page.Name = "Roams";
            page.Layers.Single(layer => layer.Name == Strings.MarkerBlueStars).IsOn = true;

            using (var file = new SettingsService(folder, TimeProvider.System))
            {
                file.Change(_ => app.Settings.Current);
            }

            using var read = new SettingsService(folder, TimeProvider.System);
            Assert.Null(read.LoadProblem);
            var again = new TestApp(read.Current);
            Assert.Equal((id, "Roams"), (again.Shell.Workspaces.Current.Id, again.Shell.Workspaces.Current.Name));
            Assert.Equal(SystemMarkers.IceBelts | SystemMarkers.BlueStars, again.Settings.Current.Markers);

            // A change on the screen does not touch it.
            Choose(again, "map", LensKind.War);
            Assert.Equal(WorkspaceIds.Custom, again.Shell.Workspaces.Current.Id);
            Pick(again, id);
            Assert.Equal(LensKind.Security, again.Panel<MapViewModel>("map").Lens.Value);

            var other = Page(again);
            other.DeleteCommand.Execute(null);
            Assert.Equal(WorkspaceIds.Custom, again.Shell.Workspaces.Current.Id);
            Assert.Equal(LensKind.War, again.Panel<MapViewModel>("map").Lens.Value);
            Assert.DoesNotContain(again.Shell.Workspaces.Choices, choice => choice.Id == id);
            Assert.Equal(WorkspaceIds.Custom, other.Selected.Id);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_workspace_can_have_more_maps_each_about_something_else()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Hunt);
        var page = Page(app);

        page.AddMapCommand.Execute(null);
        page.AddMapCommand.Execute(null);

        Assert.Equal(["map", "map-2", "map-3"], page.Maps.Select(map => map.Id));
        Assert.Equal((LensKind.Security, GroundKind.None), (page.Maps[1].Lens.Value, page.Maps[1].Ground.Value));
        page.Maps[1].Lens = Lenses.Kinds.Single(kind => kind.Value == LensKind.War);
        Assert.Equal(LensKind.War, app.Panel<MapViewModel>("map-2").Lens.Value);
        Assert.Equal(LensKind.Intel, app.Panel<MapViewModel>("map").Lens.Value);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);

        Pick(app, WorkspaceIds.Travel);
        Assert.DoesNotContain("map-2", app.Settings.Current.Layout!.Panels);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Contains("map-2", app.Settings.Current.Layout!.Panels);

        // The free number is used again.
        page.Maps[1].CloseCommand.Execute(null);
        Assert.Equal(["map", "map-3"], page.Maps.Select(map => map.Id));
        page.AddMapCommand.Execute(null);
        Assert.Equal(LensKind.Security, page.Maps.Single(map => map.Id == "map-2").Lens.Value);

        // Custom has nothing saved yet, and a layout of its own only once something moves.
        var fresh = Page(new TestApp());
        fresh.AddMapCommand.Execute(null);
        Assert.Equal(["map", "map-2"], fresh.Maps.Select(map => map.Id));
    }

    [Fact]
    public void What_is_on_the_screen_can_be_put_into_a_workspace()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Travel);
        Choose(app, "map", LensKind.Ratting);
        var page = Page(app);
        Assert.False(page.CanTakeScreen);
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Hunt);
        Assert.True(page.CanTakeScreen);

        page.TakeScreenCommand.Execute(null);

        Assert.False(page.CanTakeScreen);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);
        Pick(app, WorkspaceIds.Travel);
        Assert.Equal(LensKind.Travel, app.Panel<MapViewModel>("map").Lens.Value);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Equal(LensKind.Ratting, app.Panel<MapViewModel>("map").Lens.Value);
        Assert.Contains("route", app.Settings.Current.Layout!.Panels);
        Pick(app, WorkspaceIds.Custom);
        Assert.Equal(LensKind.Ratting, app.Panel<MapViewModel>("map").Lens.Value);
    }

    [Fact]
    public void Panels_can_be_taken_out_of_a_layout_and_put_back()
    {
        var layout = SavedLayout.Default with
        {
            Windows = [new(0, 0, 300, 300, new(AreaKind.Tabs, Panels: ["route"], Front: "route"))],
            Folded = [new("jumps", WindowEdge.Left)],
        };

        var less = layout.Without("route").Without("jumps").Without("details");
        Assert.Equal(["map", "regions", "intel", "kills", "camps", "game-log"], less.Panels);
        Assert.Empty(less.Windows!);
        Assert.Equal(0.23, less.Main.Areas![1].Share);
        Assert.Equal(AreaKind.Tabs, less.Main.Areas[1].Kind);

        // The place for maps stays, and gets them back.
        var none = less.Panels.Aggregate(less, (left, panel) => left.Without(panel));
        Assert.Empty(none.Panels);
        var back = none.With("map", isMain: true).With("details", isMain: false).With("intel", isMain: false);
        Assert.Equal(["map", "details", "intel"], back.Panels);
        Assert.Equal((AreaKind.Row, "map", "details"), (back.Main.Kind, back.Main.Areas![0].Front, back.Main.Areas[1].Front));
        Assert.Same(back, back.With("intel", isMain: false));
    }

    [Fact]
    public void The_bar_saves_changes_names_and_resets_without_the_options()
    {
        var app = new TestApp();
        var bar = app.Shell.WorkspaceBar;
        Assert.Equal([.. WorkspaceIds.Presets, WorkspaceIds.Custom], bar.Tabs.Select(tab => tab.Choice.Id));
        Assert.Equal((false, false, false), (bar.CanSave, bar.CanReset, bar.CanRename));

        bar.Tabs.Single(tab => tab.Choice.Id == WorkspaceIds.Hunt).Pick.Execute(null);
        Assert.Equal(WorkspaceIds.Hunt, bar.Tabs.Single(tab => tab.IsCurrent).Choice.Id);
        Assert.Equal((false, true, WorkspaceIds.Custom), (bar.CanSave, bar.CanReset, bar.Others.Single().Choice.Id));

        // A change goes back into the workspace it was made in.
        Choose(app, "map", LensKind.War);
        Assert.Equal((WorkspaceIds.Custom, true, "Save changes in “Hunt”"), (app.Shell.Workspaces.Current.Id, bar.CanSave, bar.SaveText));
        bar.SaveCommand.Execute(null);
        Assert.Equal((WorkspaceIds.Hunt, true, false), (app.Shell.Workspaces.Current.Id, app.Shell.Workspaces.IsChanged(WorkspaceIds.Hunt), bar.CanSave));
        bar.ResetCommand.Execute(null);
        Assert.Equal((LensKind.Intel, false), (app.Panel<MapViewModel>("map").Lens.Value, app.Shell.Workspaces.IsChanged(WorkspaceIds.Hunt)));

        Assert.False(bar.SaveAsCommand.CanExecute(null));
        bar.Name = " Roams ";
        bar.SaveAsCommand.Execute(null);
        Assert.Equal(("Roams", "Roams", true), (app.Shell.Workspaces.Current.Name, bar.Name, bar.CanRename));
        bar.Name = "Gangs";
        bar.RenameCommand.Execute(null);
        Assert.Equal("Gangs", bar.Tabs.Single(tab => tab.IsCurrent).Name);
    }

    [Fact]
    public void A_preset_comes_back_with_the_sizes_and_tabs_it_was_left_with_until_it_is_reset()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Hunt);
        var usual = app.Settings.Current.Layout!;
        var wider = usual with { Main = usual.Main with { Areas = [usual.Main.Areas![0] with { Share = 0.6, Front = "regions" }, usual.Main.Areas[1] with { Share = 0.4 }] } };
        app.Settings.Change(s => s with { Layout = wider });
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);

        Pick(app, WorkspaceIds.Travel);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Equal((0.6, "regions"), (app.Settings.Current.Layout!.Main.Areas![0].Share, app.Settings.Current.Layout.Main.Areas![0].Front));

        app.Shell.Workspaces.Reset(WorkspaceIds.Hunt);
        Assert.Equal(usual.Main.Areas![0].Share, app.Settings.Current.Layout!.Main.Areas![0].Share);
        Assert.DoesNotContain(WorkspaceIds.Hunt, app.Settings.Current.LeftWorkspaces!.Keys);
    }

    [Theory]
    [InlineData(WorkspaceIds.Explore)]
    [InlineData(WorkspaceIds.Hunt)]
    [InlineData(WorkspaceIds.Intel)]
    [InlineData(WorkspaceIds.Strategic)]
    [InlineData(WorkspaceIds.Travel)]
    public void Presets_only_name_panels_that_exist(string id)
    {
        var app = new TestApp(platform: new Platform(Device: Capabilities.ClientLogs));
        string[] ids = [.. PanelsOf(WorkspacePresets.Of(id).Layout!.Main)];

        Assert.Equal(ids.Distinct(), ids);
        Assert.All(ids, id => Assert.NotNull(app.Shell.Panels.Find(id)));
    }

    private static WorkspaceOptionsViewModel Page(TestApp app) => app.Options<WorkspaceOptionsViewModel>("workspaces");

    private static void Pick(TestApp app, string id) => app.Shell.Workspaces.Current = app.Shell.Workspaces.Choices.Single(choice => choice.Id == id);

    private static void Choose(TestApp app, string map, LensKind lens) => app.Panel<MapViewModel>(map).Lens = Lenses.Kinds.Single(kind => kind.Value == lens);

    private static IEnumerable<string> PanelsOf(SavedArea area) => [.. area.Panels ?? [], .. (area.Areas ?? []).SelectMany(PanelsOf)];
}
