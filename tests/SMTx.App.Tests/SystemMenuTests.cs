using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Details;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

/// <summary>The right-click menu of a system on the map.</summary>
public sealed class SystemMenuTests
{
    private static readonly string[] Everything =
    [
        "SetDestination", "AddWaypoint", "ClearRoute", "ShowDetails", "ToggleBookmark", "StartRoute", "Avoid", "AvoidConstellation", "AvoidRegion", "ChooseCharacters", "SetDestinationAll",
        "AddWaypointAll", "ClearRouteAll", "ToggleReach", "JumpFromHere", "JumpToHere", "JumpThroughHere", "ShowOnMap", "ShowConstellation", "ShowRegion", "ShowInUniverse", "CopyName", "CopyInGameLink", "OpenDotlan", "OpenZKillboard",
    ];

    [Fact]
    public void The_heading_says_where_the_system_is_and_how_far()
    {
        using var session = new LiveSession();
        session.App.Navigation.Select(FakeNewEden.Tama);
        var actions = Actions(session.App);
        var tama = session.App.Maps.Data[FakeNewEden.Tama];
        Assert.Equal(("Tama", tama.Security.ToShortText()), (actions.Name, actions.Security));
        Assert.Equal($"Lowsec · {session.App.Maps.Data[tama.Constellation].Name.English} · The Citadel", actions.Place);
        int jumps = session.Live.JumpsBetween(TestApp.Jita, FakeNewEden.Tama)!.Value;
        Assert.Equal($"{FakeLogs.Pilot} · {jumps}j", actions.Traveller);

        var told = new List<string?>();
        actions.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        session.Live.Activate(FakeLogs.Other);
        Assert.Contains(nameof(actions.Traveller), told);
        Assert.StartsWith($"{FakeLogs.Other} · ", actions.Traveller, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_character_there_is_no_distance_but_routes_can_still_be_planned()
    {
        var app = new TestApp();
        var actions = Actions(app);
        Assert.Equal(("", "", null, false), (actions.Security, actions.Place, actions.Traveller, actions.ShowDetailsCommand.CanExecute(null)));

        app.Navigation.Select(TestApp.Jita);
        Assert.Null(actions.Traveller);
        Assert.True(actions.SetDestinationCommand.CanExecute(null));
    }

    [Fact]
    public void Details_come_to_the_front_and_places_are_shown()
    {
        var app = new TestApp();
        var asked = new List<object>();
        app.Navigation.PanelRequested += id => asked.Add(id);
        app.Navigation.ConstellationRequested += id => asked.Add(id);
        app.Navigation.RegionRequested += id => asked.Add(id);
        app.Navigation.Select(TestApp.Jita);
        var actions = Actions(app);
        actions.ShowDetailsCommand.Execute(null);
        actions.ShowConstellationCommand.Execute(null);
        actions.ShowRegionCommand.Execute(null);
        var jita = app.Maps.Data[TestApp.Jita];
        Assert.Equal([DetailsViewModel.PanelId, jita.Constellation, jita.Region], asked.Where(what => what is not MapWorkspace.PanelId));
    }

    [AvaloniaFact]
    public void Every_command_is_in_the_menu_with_a_text_and_an_icon()
    {
        using var session = new LiveSession();
        var (window, map, items) = Open(session.App);
        var actions = Actions(session.App);
        var commands = items.Where(item => item.Command is not null).Select(item => item.Command!).ToHashSet();
        foreach (string name in Everything)
        {
            Assert.Contains((System.Windows.Input.ICommand)typeof(SystemActions).GetProperty(name + "Command")!.GetValue(actions)!, commands);
        }

        Assert.All(items.Where(item => !item.Classes.Contains("heading")), item =>
        {
            Assert.False(string.IsNullOrEmpty(item.Header as string));
            Assert.NotNull(Geometry.Parse((string)item.Icon!));
        });
        Assert.True(items.Single(item => item.Name == "SeveralItem").IsVisible);
        map.ContextFlyout!.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void Items_say_what_they_would_do_now()
    {
        var app = new TestApp();
        var (window, map, items) = Open(app);
        var bookmark = items.Single(item => item.Command == Actions(app).ToggleBookmarkCommand);
        Assert.Equal(Strings.AddBookmark, bookmark.Header);
        bookmark.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((Strings.RemoveBookmark, false), (bookmark.Header, items.Single(item => item.Name == "SeveralItem").IsVisible));
        map.ContextFlyout!.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void Keys_skip_the_heading_open_submenus_and_run_commands()
    {
        var app = new TestApp();
        var (window, map, items) = Open(app);
        var top = TopLevel.GetTopLevel(items[0])!;
        var route = items.Single(item => (item.Header as string) == Strings.PanelRoute);
        Assert.Equal((false, true), (items[0].IsSelected, items[1].IsSelected));
        Press(PhysicalKey.ArrowUp);
        Press(PhysicalKey.ArrowDown);
        Assert.Equal((false, true), (items[0].IsSelected, items[1].IsSelected));
        for (int i = 0; i < 10 && !route.IsSelected; i++)
        {
            Press(PhysicalKey.ArrowDown);
        }

        Press(PhysicalKey.ArrowRight);
        Assert.True(route.IsSubMenuOpen);
        Press(PhysicalKey.ArrowLeft);
        Assert.Equal((false, true), (route.IsSubMenuOpen, map.ContextFlyout!.IsOpen));
        Press(PhysicalKey.Escape);
        Assert.False(map.ContextFlyout.IsOpen);

        map.ContextFlyout.ShowAt(map);
        Dispatcher.UIThread.RunJobs();
        top = TopLevel.GetTopLevel(items[1])!;
        Press(PhysicalKey.Enter);
        Assert.Equal((false, TestApp.Jita), (map.ContextFlyout.IsOpen, Assert.Single(app.Travel.Routes.Stops)));
        window.Close();

        void Press(PhysicalKey key)
        {
            top.KeyPressQwerty(key, RawInputModifiers.None);
            top.KeyReleaseQwerty(key, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Long_texts_wrap()
    {
        var (window, map, items) = Open(new TestApp());
        double normal = items[1].Bounds.Height;
        items[1].Header = string.Join(' ', Enumerable.Repeat("long", 30));
        Dispatcher.UIThread.RunJobs();
        Assert.True(items[1].Bounds.Height > normal * 2, $"{normal} became {items[1].Bounds.Height}");
        map.ContextFlyout!.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void The_menu_closes_when_another_system_is_selected()
    {
        var app = new TestApp();
        var (window, map, _) = Open(app);
        app.Navigation.Select(TestApp.Jita);
        Assert.True(map.ContextFlyout!.IsOpen);
        app.Navigation.Select(FakeNewEden.Tama);
        Assert.False(map.ContextFlyout.IsOpen);
        window.Close();
    }

    private static SystemActions Actions(TestApp app) => app.Panel<MapViewModel>("map").Actions;

    /// <summary>Opens the right-click menu for Jita.</summary>
    private static (Window Window, MapControl Map, IReadOnlyList<MenuItem> Items) Open(TestApp app)
    {
        var window = new Window { Width = 900, Height = 700, Content = new MapView { DataContext = app.Panel<MapViewModel>("map") } };
        window.Show();
        app.Navigation.Select(TestApp.Jita);
        Dispatcher.UIThread.RunJobs();
        var map = window.GetVisualDescendants().OfType<MapControl>().Single();
        map.ContextFlyout!.ShowAt(map);
        Dispatcher.UIThread.RunJobs();
        return (window, map, [.. All(((MenuFlyout)map.ContextFlyout).Items)]);
    }

    private static IEnumerable<MenuItem> All(IEnumerable<object?> items) => items.OfType<MenuItem>().SelectMany(item => All(item.Items).Prepend(item));
}
