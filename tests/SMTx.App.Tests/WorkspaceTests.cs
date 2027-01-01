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
    /// <summary>Has few panels, so that tests that move them do not depend on the app's own workspaces.</summary>
    internal static readonly StoredWorkspace Simple = new(WorkspaceIds.Travel, new(new(new SavedArea(AreaKind.Row, Areas:
        [
            new(AreaKind.Tabs, 0.77, Panels: ["map", "regions"], Front: "map", IsMain: true),
            new(AreaKind.Column, 0.23, Areas: [new(AreaKind.Tabs, 0.5, Panels: ["route", "connections"], Front: "route"), new(AreaKind.Tabs, 0.5, Panels: ["jumps", "details"], Front: "jumps")]),
        ]))));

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

        Assert.Equal((ValueKind.Sovereignty, BackgroundKind.Owner), (map.Value.Value, map.Background.Value));
        Assert.Contains(nameof(MapViewModel.Value), told);
        var now = app.Settings.Current;
        Assert.Equal((SystemMarkers.None, false, true), (now.Layers.Markers, now.Layers.Holes, now.Layers.Bridges));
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
            var app = new TestApp(new AppSettings(Layers: new(SystemMarkers.IceBelts), Layout: mine));
            Choose(app, "map", ValueKind.War);
            Choose(app, "map-2", ValueKind.Ratting);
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
            Assert.Equal(ValueKind.Security, again.Panel<MapViewModel>("map").Value.Value);

            Pick(again, WorkspaceIds.Custom);
            Assert.Equal((SystemMarkers.IceBelts, ValueKind.War), (again.Settings.Current.Layers.Markers, again.Panel<MapViewModel>("map").Value.Value));
            Assert.Equal(ValueKind.Ratting, again.Panel<MapViewModel>("map-2").Value.Value);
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
        var app = new TestApp(new AppSettings(Layers: new(SystemMarkers.IceBelts)));
        bool told = false;
        app.Shell.Workspaces.PropertyChanged += (_, _) => told = true;
        Pick(app, WorkspaceIds.Travel);
        told = false;

        app.Travel.Routes.ChangeLayers(s => s with { Bridges = false });

        Assert.True(told);
        Assert.Equal(WorkspaceIds.Custom, app.Shell.Workspaces.Current.Id);
        Assert.Equal(ValueKind.Intel, app.Panel<MapViewModel>("map").Value.Value);

        Pick(app, WorkspaceIds.Travel);
        Assert.True(app.Settings.Current.Layers.Bridges);
        Choose(app, "map", ValueKind.War);
        Assert.Equal(WorkspaceIds.Custom, app.Shell.Workspaces.Current.Id);

        Pick(app, WorkspaceIds.Travel);
        Assert.Equal(ValueKind.Intel, app.Panel<MapViewModel>("map").Value.Value);
        Pick(app, WorkspaceIds.Custom);
        Assert.Equal((ValueKind.War, SystemMarkers.All), (app.Panel<MapViewModel>("map").Value.Value, app.Settings.Current.Layers.Markers));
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
    public void Region_names_behind_the_systems_are_a_layer_of_the_workspace()
    {
        var app = new TestApp();
        var options = app.Options<MapOptionsViewModel>("map");
        Assert.True(options.RegionNames);

        options.RegionNames = false;

        Assert.False(app.Settings.Current.MapOptions.RegionNames);
        var saved = SavedWorkspace.Of(app.Settings.Current, new Dictionary<string, MapLook>());
        Assert.False(saved.Layers.RegionNames);
        Assert.False(saved.In(new AppSettings()).Layers.RegionNames);
        Pick(app, WorkspaceIds.Strategic);
        Assert.True(options.RegionNames);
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

        Pick(app, WorkspaceIds.Strategic);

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

        page.Layers.Single(layer => layer.Name == Strings.MarkerBlueStars).IsOn = true;
        page.Maps.Single().Value = ValueCalculator.Kinds.Single(kind => kind.Value == ValueKind.War);
        Assert.Equal(0, loaded);
        page.Panels.Single(panel => panel.Id == "jumps").IsOn = true;
        page.Panels.Single(panel => panel.Id == "kills").IsOn = false;

        Assert.Equal(2, loaded);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);
        Assert.True(page.IsChanged);
        Assert.True(app.Settings.Current.Layers.Markers.HasFlag(SystemMarkers.BlueStars));
        Assert.Equal(ValueKind.War, app.Panel<MapViewModel>("map").Value.Value);

        Pick(app, WorkspaceIds.Travel);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Equal(ValueKind.War, app.Panel<MapViewModel>("map").Value.Value);
        Assert.Contains("jumps", app.Settings.Current.Layout!.Panels);
        Assert.DoesNotContain("kills", app.Settings.Current.Layout.Panels);

        page.ResetCommand.Execute(null);
        Assert.False(page.IsChanged);
        Assert.Equal(ValueKind.Intel, app.Panel<MapViewModel>("map").Value.Value);
        Assert.False(app.Settings.Current.Layers.Markers.HasFlag(SystemMarkers.BlueStars));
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
        Assert.False(app.Settings.Current.Layers.Bridges);

        // Custom, while it is not in use.
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Custom);
        page.Layers.Single(layer => layer.Name == Strings.MarkerIce).IsOn = false;
        Pick(app, WorkspaceIds.Custom);
        Assert.False(app.Settings.Current.Layers.Markers.HasFlag(SystemMarkers.IceBelts));
        Assert.True(app.Settings.Current.Layers.Markers.HasFlag(SystemMarkers.BlueStars));
        Assert.True(app.Settings.Current.Layers.Bridges);
    }

    [Fact]
    public void Workspaces_can_be_added_named_and_deleted_and_are_still_there_after_a_restart()
    {
        string folder = Directory.CreateTempSubdirectory("smtx-workspaces").FullName;
        try
        {
            var app = new TestApp(new AppSettings(Layers: new(SystemMarkers.IceBelts)));
            var page = Page(app);
            page.CopyCommand.Execute(null);

            // The copy of what is on screen is now in use, and Custom is kept.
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
            Assert.Equal(SystemMarkers.IceBelts | SystemMarkers.BlueStars, again.Settings.Current.Layers.Markers);

            // A change on screen does not affect it.
            Choose(again, "map", ValueKind.War);
            Assert.Equal(WorkspaceIds.Custom, again.Shell.Workspaces.Current.Id);
            Pick(again, id);
            Assert.Equal(ValueKind.Security, again.Panel<MapViewModel>("map").Value.Value);

            var other = Page(again);
            other.DeleteCommand.Execute(null);
            Assert.Equal(WorkspaceIds.Custom, again.Shell.Workspaces.Current.Id);
            Assert.Equal(ValueKind.War, again.Panel<MapViewModel>("map").Value.Value);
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
        Assert.Equal((ValueKind.Security, BackgroundKind.None), (page.Maps[1].Value.Value, page.Maps[1].Background.Value));
        page.Maps[1].Value = ValueCalculator.Kinds.Single(kind => kind.Value == ValueKind.War);
        Assert.Equal(ValueKind.War, app.Panel<MapViewModel>("map-2").Value.Value);
        Assert.Equal(ValueKind.Intel, app.Panel<MapViewModel>("map").Value.Value);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);

        Pick(app, WorkspaceIds.Travel);
        Assert.DoesNotContain("map-2", app.Settings.Current.Layout!.Panels);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Contains("map-2", app.Settings.Current.Layout!.Panels);

        // The freed number is used again.
        page.Maps[1].CloseCommand.Execute(null);
        Assert.Equal(["map", "map-3"], page.Maps.Select(map => map.Id));
        page.AddMapCommand.Execute(null);
        Assert.Equal(ValueKind.Security, page.Maps.Single(map => map.Id == "map-2").Value.Value);

        // Custom has nothing saved yet, and only gets a layout of its own once something is moved.
        var fresh = Page(new TestApp());
        fresh.AddMapCommand.Execute(null);
        Assert.Equal(["map", "map-2"], fresh.Maps.Select(map => map.Id));
    }

    [Fact]
    public void What_is_on_the_screen_can_be_put_into_a_workspace()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Travel);
        Choose(app, "map", ValueKind.Ratting);
        var page = Page(app);
        Assert.False(page.CanSaveScreen);
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Hunt);
        Assert.True(page.CanSaveScreen);

        page.SaveScreenToWorkspaceCommand.Execute(null);

        Assert.False(page.CanSaveScreen);
        Assert.Equal(WorkspaceIds.Hunt, app.Shell.Workspaces.Current.Id);
        Pick(app, WorkspaceIds.Travel);
        Assert.Equal(ValueKind.Intel, app.Panel<MapViewModel>("map").Value.Value);
        Pick(app, WorkspaceIds.Hunt);
        Assert.Equal(ValueKind.Ratting, app.Panel<MapViewModel>("map").Value.Value);
        Assert.Contains("route", app.Settings.Current.Layout!.Panels);
        Pick(app, WorkspaceIds.Custom);
        Assert.Equal(ValueKind.Ratting, app.Panel<MapViewModel>("map").Value.Value);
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

        // The place for maps is kept, and maps go back into it.
        var none = less.Panels.Aggregate(less, (left, panel) => left.Without(panel));
        Assert.Empty(none.Panels);
        var back = none.With("map", isMain: true).With("details", isMain: false).With("intel", isMain: false);
        Assert.Equal(["map", "details", "intel"], back.Panels);
        Assert.Equal((AreaKind.Row, "map", "details"), (back.Main.Kind, back.Main.Areas![0].Front, back.Main.Areas[1].Front));
        Assert.Same(back, back.With("intel", isMain: false));
    }

    [Fact]
    public void Panels_can_be_split_off_moved_sorted_and_sized_in_a_layout()
    {
        var right = new SavedArea(AreaKind.Tabs, 0.25, Panels: ["details", "intel", "kills", "bookmarks"], Front: "bookmarks");
        var layout = new SavedLayout(new(AreaKind.Row, Areas: [new(AreaKind.Tabs, 0.75, Panels: ["map", "regions"], Front: "map", IsMain: true), right]));

        // Two groups side by side, with a low one below both.
        layout = layout.SplitOff("bookmarks", WindowEdge.Bottom, isMain: false).SplitOff("kills", WindowEdge.Right, isMain: false).MoveTo("intel", 2).Resize([1], [300, 100]);
        Assert.Equal("Row(Tabs(map,regions),Column(Row(Tabs(details),Tabs(kills,intel)),Tabs(bookmarks)))", layout.Arrangement);
        Assert.Equal((0.25, 0.75, 0.25), (layout.Main.Areas![1].Share, layout.Main.Areas[1].Areas![0].Share, layout.Main.Areas[1].Areas![1].Share));
        Assert.Equal(["map", "details", "kills", "bookmarks"], layout.Groups.Select(group => group.Front));
        Assert.Equal([true, false, false, false], layout.Groups.Select(group => group.IsMain));

        // A third group in the same direction joins the same row or column.
        var three = layout.SplitOff("intel", WindowEdge.Right, isMain: false);
        Assert.Equal("Row(Tabs(map,regions),Column(Row(Tabs(details),Tabs(kills),Tabs(intel)),Tabs(bookmarks)))", three.Arrangement);
        Assert.Equal([0.5, 0.25, 0.25], three.Main.Areas![1].Areas![0].Areas!.Select(area => area.Share));

        // Moving the last panel out of a group removes the group.
        Assert.Equal("Row(Tabs(map,regions),Column(Tabs(kills,intel,details),Tabs(bookmarks)))", layout.MoveTo("details", 2).Arrangement);
        Assert.Equal(["intel", "kills"], layout.Shift("intel", -1).Groups[2].Panels);
        Assert.Equal("intel", layout.InFront("intel").Groups[2].Front);

        // Moves that make no sense change nothing.
        Assert.Same(layout, layout.SplitOff("details", WindowEdge.Top, isMain: false));
        Assert.Same(layout, layout.MoveTo("intel", 2));
        Assert.Same(layout, layout.MoveTo("intel", 9));
        Assert.Same(layout, layout.MoveTo("route", 1));

        // Maps always keep a place, but no empty place is left beside another.
        var maps = layout.SplitOff("regions", WindowEdge.Bottom, isMain: true);
        Assert.Equal([true, true], maps.Groups.Take(2).Select(group => group.IsMain));
        Assert.Equal(layout.Arrangement, maps.MoveTo("regions", 0).Arrangement);

        // Moved in from a separate window.
        var away = layout with { Windows = [new(0, 0, 300, 300, new(AreaKind.Tabs, Panels: ["route"], Front: "route"))] };
        Assert.Equal(["bookmarks", "route"], away.MoveTo("route", 3).Groups[3].Panels);
        Assert.Empty(away.MoveTo("route", 3).Windows!);
    }

    [Fact]
    public void The_places_of_a_workspace_are_set_in_the_options()
    {
        var app = new TestApp(new AppSettings(Workspaces: [Simple]));
        Pick(app, WorkspaceIds.Travel);
        Pick(app, WorkspaceIds.Hunt);
        var page = Page(app);
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Travel);
        var (places, before) = (page.Places, app.Settings.Current.Layout);

        places.Choose("connections");
        Assert.Equal((true, Strings.PanelConnections), (places.HasChosen, places.ChosenName));
        places.SplitOffCommand.Execute(WindowEdge.Bottom);
        places.Resize([1], [5, 1, 4]);

        Assert.Equal(before, app.Settings.Current.Layout);
        Assert.False(places.SplitOffCommand.CanExecute(WindowEdge.Bottom));
        Pick(app, WorkspaceIds.Travel);
        Assert.Equal("Row(Tabs(map,regions),Column(Tabs(route),Tabs(connections),Tabs(jumps,details)))", app.Settings.Current.Layout!.Arrangement);

        // The sizes set in the options, not the ones on screen when the workspace was left.
        Assert.Equal([0.5, 0.1, 0.4], app.Settings.Current.Layout.Main.Areas![1].Areas!.Select(area => area.Share));

        // The workspace in use changes straight away, and maps stay with maps.
        places.Choose("map");
        Assert.Equal([false, false, false, false], places.Layout.Groups.Select(places.CanMoveTo));
        places.Choose("details");
        Assert.Equal([true, true, true, false], places.Layout.Groups.Select(places.CanMoveTo));
        places.MoveTo(1);
        places.InFrontCommand.Execute(null);
        Assert.Equal((WorkspaceIds.Travel, "details"), (app.Shell.Workspaces.Current.Id, app.Settings.Current.Layout!.Groups[1].Front));
        Assert.False(places.InFrontCommand.CanExecute(null));
        places.EarlierCommand.Execute(null);
        Assert.Equal(["details", "route"], app.Settings.Current.Layout.Groups[1].Panels);
        Assert.Equal((false, true), (places.EarlierCommand.CanExecute(null), places.LaterCommand.CanExecute(null)));

        page.Panels.Single(panel => panel.Id == "details").IsOn = false;
        Assert.False(places.HasChosen);
    }

    [Fact]
    public void A_map_opens_with_what_its_workspace_says_and_goes_back_in_the_others()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.Hunt);
        var map = app.Panel<MapViewModel>("map");
        map.Navigator.Resize(new SKSize(800, 600));
        map.Navigator.ShowRegion(new(10000002), animate: false);
        map.IsFollowing = true;
        var camera = map.Navigator.Camera;
        var page = Page(app);
        page.AddMapCommand.Execute(null);
        page.Selected = page.Choices.Single(choice => choice.Id == WorkspaceIds.Travel);
        page.AddMapCommand.Execute(null);
        Assert.Equal(Strings.MapStartLeft, page.Maps[0].Start.Name);

        // The workspace is not in use yet, so nothing moves.
        Start(page.Maps[0], $"{Strings.Frontlines}: {Strings.WarzoneCaldari}");
        Start(page.Maps[1], "Domain");
        Assert.True(map.IsWhole);
        Assert.Equal((ValueKind.War, BackgroundKind.Occupier), (page.Maps[0].Value.Value, page.Maps[0].Background.Value));
        page.Maps[0].Background = ValueCalculator.Backgrounds.Single(background => background.Value == BackgroundKind.Storms);
        Assert.Contains(page.Places.PanelsIn(["map"]), panel => panel.Name.EndsWith(Strings.WarzoneCaldari, StringComparison.Ordinal));

        Pick(app, WorkspaceIds.Travel);
        var second = app.Panel<MapViewModel>("map-2");
        Assert.Equal((true, "Domain", false), (map.IsCaldariWar, second.OnlyRegion.Name, map.IsFollowing));
        Assert.Equal((ValueKind.War, BackgroundKind.Storms), (map.Value.Value, map.Background.Value));
        Assert.Equal(WorkspaceIds.Travel, app.Shell.Workspaces.Current.Id);

        // Going elsewhere on screen does not change the workspace, even if something else turns it into Custom.
        map.OnlyRegion = map.RegionChoices[0];
        Assert.Equal(WorkspaceIds.Travel, app.Shell.Workspaces.Current.Id);
        app.Travel.Routes.ChangeLayers(s => s with { Bridges = false });
        Assert.Equal((WorkspaceIds.Custom, 2), (app.Shell.Workspaces.Current.Id, app.Shell.Workspaces.ContentOf(WorkspaceIds.Custom).Starts!.Count));

        // The map is where the player left it, even after a restart.
        app.Maps.SaveViews();
        var again = new TestApp(app.Settings.Current);
        Pick(again, WorkspaceIds.Hunt);
        var back = again.Panel<MapViewModel>("map");
        Assert.Equal((true, camera, true, ValueKind.Intel), (back.IsWhole, back.Navigator.Camera, back.IsFollowing, back.Value.Value));
        Assert.Null(again.Settings.Current.MapsBefore);
        Pick(again, WorkspaceIds.Travel);
        Assert.True(back.IsCaldariWar);

        // The workspace in use follows straight away, but only the map that was changed.
        var here = Page(again);
        again.Panel<MapViewModel>("map-2").OnlyRegion = back.RegionChoices[0];
        Start(here.Maps[0], $"{Strings.Frontlines}: {Strings.WarzoneMinmatar}");
        Assert.Equal((true, true), (back.IsMinmatarWar, again.Panel<MapViewModel>("map-2").IsWhole));
        Start(here.Maps[0], Strings.MapStartLeft);
        Assert.Equal((true, camera), (back.IsWhole, back.Navigator.Camera));

        static void Start(WorkspaceMap map, string name) => map.Start = map.StartChoices.Single(choice => choice.Name == name);
    }

    [Fact]
    public void Faction_warfare_has_a_map_of_each_warzone()
    {
        var app = new TestApp();
        Pick(app, WorkspaceIds.FactionWarfare);
        var (one, other) = (app.Panel<MapViewModel>("map"), app.Panel<MapViewModel>("map-2"));
        Assert.Equal((true, true), (one.IsMinmatarWar, other.IsCaldariWar));
        Assert.Equal((ValueKind.War, BackgroundKind.Occupier), (other.Value.Value, other.Background.Value));

        Pick(app, WorkspaceIds.Hunt);
        Assert.Equal((true, ValueKind.Intel), (one.IsWhole, one.Value.Value));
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

        // A change is saved back into the workspace it was made in.
        Choose(app, "map", ValueKind.War);
        Assert.Equal((WorkspaceIds.Custom, true, "Save changes in “Hunt”"), (app.Shell.Workspaces.Current.Id, bar.CanSave, bar.SaveText));
        bar.SaveCommand.Execute(null);
        Assert.Equal((WorkspaceIds.Hunt, true, false), (app.Shell.Workspaces.Current.Id, app.Shell.Workspaces.IsChanged(WorkspaceIds.Hunt), bar.CanSave));
        bar.ResetCommand.Execute(null);
        Assert.Equal((ValueKind.Intel, false), (app.Panel<MapViewModel>("map").Value.Value, app.Shell.Workspaces.IsChanged(WorkspaceIds.Hunt)));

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
    [InlineData(WorkspaceIds.FactionWarfare)]
    public void Presets_only_name_panels_that_exist(string id)
    {
        var app = new TestApp(platform: new Platform(Device: Capabilities.ClientLogs));
        string[] ids = [.. PanelsOf(WorkspacePresets.Of(id).Layout!.Main)];

        Assert.Equal(ids.Distinct(), ids);
        Assert.All(ids, id => Assert.NotNull(app.Shell.Panels.Find(id)));
    }

    private static WorkspaceOptionsViewModel Page(TestApp app) => app.Options<WorkspaceOptionsViewModel>("workspaces");

    private static void Pick(TestApp app, string id) => app.Shell.Workspaces.Current = app.Shell.Workspaces.Choices.Single(choice => choice.Id == id);

    private static void Choose(TestApp app, string map, ValueKind valueKind) => app.Panel<MapViewModel>(map).Value = ValueCalculator.Kinds.Single(kind => kind.Value == valueKind);

    private static IEnumerable<string> PanelsOf(SavedArea area) => [.. area.Panels ?? [], .. (area.Areas ?? []).SelectMany(PanelsOf)];
}
