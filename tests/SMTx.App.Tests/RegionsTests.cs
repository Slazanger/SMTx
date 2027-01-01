using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Maps;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Tests.World;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

/// <summary>The overview map of all regions.</summary>
public sealed class RegionsTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void Boxes_keep_the_places_that_the_layout_gives_them()
    {
        var app = new TestApp();
        var panel = app.Panel<RegionsViewModel>("regions");
        Assert.Equal(
            RegionsLayout.Place(app.Maps.Data).Select(box => (box.Region, box.X + (RegionsLayout.BoxWidth / 2), box.Y + (RegionsLayout.BoxHeight / 2))),
            panel.Items.Select(item => (item.Id, item.CentreX, item.CentreY)));
        Assert.Equal(RegionsLayout.Links(app.Maps.Data), panel.Links.Select(link => (link.A.Id, link.B.Id)));
        Assert.True(RegionsView.NodeWidth <= RegionsLayout.BoxWidth && RegionsView.NodeHeight <= RegionsLayout.BoxHeight);
    }

    [Fact]
    public void A_selected_region_picks_out_its_neighbours_and_dims_the_rest()
    {
        var app = new TestApp();
        var panel = app.Panel<RegionsViewModel>("regions");
        var (forge, lonetrek, delve) = (Item(panel, "The Forge"), Item(panel, "Lonetrek"), Item(panel, "Delve"));
        panel.Selected = forge;
        Assert.Equal((true, false, false), (forge.IsSelected, forge.IsNear, forge.IsDim));
        Assert.Equal((true, false), (lonetrek.IsNear, lonetrek.IsDim));
        Assert.Equal((false, true), (delve.IsNear, delve.IsDim));
        Assert.All(panel.Links, link => Assert.Equal((link.A == forge || link.B == forge, link.A != forge && link.B != forge), (link.IsSelected, link.IsDim)));

        // Hovering over a region adds to the highlighting, until the pointer leaves.
        panel.PointTo(delve);
        var querious = Item(panel, "Querious");
        Assert.Equal((true, false, false), (querious.IsLinked, querious.IsDim, delve.IsDim));
        Assert.True(forge.IsSelected);
        panel.PointTo(null);
        Assert.Equal((false, true), (querious.IsLinked, querious.IsDim));

        panel.ClearSelectionCommand.Execute(null);
        Assert.DoesNotContain(panel.Items, item => item.IsDim || item.IsNear || item.IsSelected);
        Assert.DoesNotContain(panel.Links, link => link.IsDim || link.IsNear || link.IsSelected);
    }

    [Fact]
    public void The_focus_reaches_as_many_connections_as_chosen()
    {
        var app = new TestApp();
        var panel = app.Panel<RegionsViewModel>("regions");
        panel.HighlightsLinks = false;
        panel.Selected = Item(panel, "The Forge");
        Assert.DoesNotContain(panel.Items, item => item.IsNear || item.IsDim);

        panel.IsFocused = true;
        var one = Near(panel);
        Assert.Equal(new RegionGraph(app.Maps.Data).NeighboursOf(panel.Selected!.Id).OrderBy(region => region.Value), one);
        panel.Reach = panel.Reaches[1];
        var two = Near(panel);
        Assert.Subset(two.ToHashSet(), one.ToHashSet());
        Assert.True(two.Count > one.Count);
        Assert.Equal(two.OrderBy(region => region.Value), one.SelectMany(region => new RegionGraph(app.Maps.Data).NeighboursOf(region)).Concat(one).Where(region => region != panel.Selected.Id).Distinct().OrderBy(region => region.Value));
        Assert.All(panel.Links, link => Assert.False(link.IsNear && (link.A.IsDim || link.B.IsDim)));
        panel.IsFocused = false;
        Assert.DoesNotContain(panel.Items, item => item.IsNear || item.IsDim);

        static List<RegionId> Near(RegionsViewModel panel) => [.. panel.Items.Where(item => item.IsNear).Select(item => item.Id).OrderBy(region => region.Value)];
    }

    [Fact]
    public void Each_subject_says_what_is_known_and_nothing_more()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        Choose(RegionOverlay.PlayerKills);
        Assert.Equal(("15", true), (Item(panel, "The Forge").Detail, Item(panel, "The Forge").Edge is not null));
        Assert.NotNull(panel.Time);
        Assert.Equal((1, 0), (Item(panel, "The Forge").Share, Item(panel, "Delve").Share)); // it has the most, and Delve none
        Choose(RegionOverlay.NpcKills);
        Assert.Equal("1,540", Item(panel, "Delve").Detail);
        Assert.Equal((1, 40 / 1540.0), (Item(panel, "Delve").Share, Item(panel, "The Forge").Share));
        Choose(RegionOverlay.Jumps);
        Assert.Equal("14,400", Item(panel, "The Forge").Detail);
        Choose(RegionOverlay.Sovereignty);
        Assert.Equal("Example Alliance", Item(panel, "Delve").Detail);
        Assert.All(panel.Items, item => Assert.Null(item.Share)); // it has the most, and Delve has none
        Choose(RegionOverlay.Incursions);
        Assert.Equal(("35%", null), (Item(panel, "The Forge").Value?.Replace(" ", "", StringComparison.Ordinal), panel.Time));
        Assert.Null(Item(panel, "Delve").Detail); // there is nothing to count
        Choose(RegionOverlay.Insurgencies);
        Assert.NotNull(Item(panel, "The Citadel").Detail);
        Choose(RegionOverlay.Intel);
        Assert.Equal(Strings.LogsOff, panel.Problem);
        Assert.All(panel.Items, item => Assert.Null(item.Reading));

        void Choose(RegionOverlay overlay)
        {
            panel.Overlay = panel.Overlays.Single(choice => choice.Value == overlay);
            app.Time.Advance(5);
        }
    }

    [Fact]
    public void Without_internet_every_subject_says_why_it_is_empty()
    {
        var panel = Open(new TestApp());
        foreach (var overlay in panel.Overlays.Where(overlay => overlay.Value != RegionOverlay.Standings))
        {
            panel.Overlay = overlay;
            Assert.NotNull(panel.Problem);
            Assert.All(panel.Items, item => Assert.Null(item.Reading));
        }
    }

    [Fact]
    public void Pointing_and_selecting_ask_for_nothing()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        int asked = _web.Count("");
        foreach (var item in panel.Items)
        {
            panel.PointTo(item);
            Assert.Contains(panel.Preview!.Facts, fact => fact.Label == Strings.ColumnSystems);
            panel.Selected = item;
            Assert.Equal((item, null), (panel.Card?.Region, panel.Preview)); // the faction is hidden where it could be mistaken for the value shown
        }

        app.Time.Advance(1);
        Assert.Equal(asked, _web.Count(""));
        panel.PointTo(null);
        Assert.Null(panel.Preview);
    }

    [Fact]
    public void The_inspector_uses_what_the_app_knows()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        panel.ShowsInspector = true;
        var inspector = panel.Inspector;
        Assert.False(inspector.HasRegion);
        panel.Selected = Item(panel, "The Forge");
        app.Time.Advance(5);
        Assert.Null(panel.Card);
        Assert.Equal("The Forge", inspector.Name);
        Assert.Contains(inspector.Summary, fact => fact.Label == Strings.ColumnSystems);
        Assert.Contains(inspector.Neighbours, neighbour => neighbour.Name == "Lonetrek");
        var lists = (inspector.Summary, inspector.Security, inspector.Neighbours);
        app.Time.Advance(60);
        Assert.Equal(lists, (inspector.Summary, inspector.Security, inspector.Neighbours)); // the card already says the same

        inspector.IsActivity = true;
        Assert.Equal(["Jumps: 14,400", "Ship losses: 12", "Pod losses: 3", "NPC kills: 40"], inspector.Metrics.Select(metric => metric.ToString()));
        Assert.NotNull(inspector.MetricsTime);
        Assert.Contains(inspector.Events, fact => fact.Label == Strings.Incursions);
        Assert.Empty(inspector.Reports);

        inspector.IsSovereignty = true;
        panel.Selected = Item(panel, "Delve");
        app.Time.Advance(5);
        Assert.Equal(["[EXMPL] Example Alliance", "[OTHER] Other Alliance"], inspector.Owners.Select(owner => owner.Name).Order());
        inspector.Owners[0].Highlight.Execute(null);
        Assert.NotNull(app.Maps.HighlightedOwner);
        panel.Dispose();
        Assert.Null(app.Maps.HighlightedOwner);
    }

    [Fact]
    public void Routes_are_marked_and_regions_can_be_avoided()
    {
        var app = new TestApp();
        var panel = Open(app);
        Assert.DoesNotContain(panel.Links, link => link.IsRoute);
        app.Travel.Routes.StartAt(TestApp.Jita);
        app.Travel.Routes.SetDestination(new SystemId(30002187)); // Amarr
        var marked = panel.Links.Where(link => link.IsRoute).ToList();
        Assert.Contains(marked, link => link.A.Name == "The Forge" || link.B.Name == "The Forge");
        Assert.Contains(marked, link => link.A.Name == "Domain" || link.B.Name == "Domain");

        (panel.ShowsInspector, panel.Selected) = (true, Item(panel, "Domain"));
        panel.Inspector.IsRoutes = true;
        Assert.Contains(panel.Inspector.RouteFacts, fact => fact == new App.Details.Fact(Strings.CharacterDestination, "Amarr"));

        panel.Selected = Item(panel, "Lonetrek");
        panel.AvoidCommand.Execute(null);
        Assert.True(panel.Avoids);
        panel.AvoidCommand.Execute(null);
        Assert.False(panel.Avoids);

        app.Travel.Routes.Clear();
        Assert.DoesNotContain(panel.Links, link => link.IsRoute);
    }

    [Fact]
    public void Choices_are_kept()
    {
        var app = new TestApp();
        var panel = app.Panel<RegionsViewModel>("regions");
        (panel.Overlay, panel.IsFocused, panel.HighlightsLinks, panel.ClickOpens, panel.ShowsInspector, panel.InspectorWidth) = (panel.Overlays[3], true, false, true, true, 400);
        panel.Reach = panel.Reaches[2];
        panel.Inspector.IsRoutes = true;
        var again = new TestApp(app.Settings.Current).Panel<RegionsViewModel>("regions");
        Assert.Equal((RegionOverlay.PlayerKills, 3, true, false, true, true, 400), (again.Overlay.Value, again.Reach.Value, again.IsFocused, again.HighlightsLinks, again.ClickOpens, again.ShowsInspector, again.InspectorWidth));
        Assert.True(again.Inspector.IsRoutes);
    }

    [AvaloniaFact]
    public void Clicks_and_keys_select_open_and_let_go()
    {
        var app = new TestApp(web: _web);
        var shown = new List<string>();
        app.Navigation.RegionRequested += region => shown.Add(app.Maps.Data[region].Name.English);
        var (window, view, panel) = Show(app, 1300, 900);
        var forge = Item(panel, "The Forge");
        Click(window, view, forge);
        Assert.Equal((forge, 0), (panel.Selected, shown.Count));
        window.MouseDown(At(view, window, forge), MouseButton.Left);
        window.MouseUp(At(view, window, forge), MouseButton.Left);
        Assert.Equal(["The Forge"], shown);

        Assert.True(BoxOf(view, forge).Focus());
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(["The Forge", "The Forge"], shown);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Null(panel.Selected);

        // The menu is for the region it was opened on.
        var delve = Item(panel, "Delve");
        window.MouseDown(At(view, window, delve), MouseButton.Right);
        window.MouseUp(At(view, window, delve), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(delve, panel.Selected);
        Assert.True(BoxOf(view, delve).ContextFlyout!.IsOpen);
        BoxOf(view, delve).ContextFlyout!.Hide();

        panel.ClearSelectionCommand.Execute(null);
        panel.ClickOpens = true;
        Click(window, view, delve);
        Assert.Equal("Delve", shown[^1]);
        Assert.Null(panel.Selected);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(1300, 900)]
    [InlineData(700, 500)]
    [InlineData(360, 640)]
    public void The_preview_stays_in_the_panel_and_beside_its_region(int width, int height)
    {
        var app = new TestApp(web: _web);
        var (window, view, panel) = Show(app, width, height);
        view.FindControl<Button>("FitButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        var card = view.FindControl<Border>("PreviewCard")!;
        var area = view.FindControl<Panel>("Area")!;
        foreach (var item in panel.Items)
        {
            window.MouseMove(At(view, window, item));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(item, panel.Preview?.Region);
            var box = BoxOf(view, item);
            var place = new Rect(card.TranslatePoint(default, area)!.Value, card.Bounds.Size);
            Assert.True(new Rect(area.Bounds.Size).Inflate(0.5).Contains(place), $"{item.Name}: {place} in {area.Bounds.Size}");
            Assert.False(place.Deflate(1).Intersects(new Rect(box.TranslatePoint(default, area)!.Value, box.TranslatePoint(new(box.Width, box.Height), area)!.Value)), item.Name);
        }

        window.MouseMove(new Point(2, 2));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((null, false), (panel.Preview, card.IsVisible));
        window.Close();
    }

    [AvaloniaFact]
    public void The_wheel_zooms_where_the_pointer_is_and_dragging_moves_the_map()
    {
        var app = new TestApp();
        var (window, view, panel) = Show(app, 1000, 700);
        var picture = view.FindControl<Viewbox>("Picture")!;
        var scroller = view.FindControl<ScrollViewer>("Scroller")!;
        var item = Item(panel, "Essence");
        double before = picture.Width;
        var at = At(view, window, item);
        for (int i = 0; i < 4; i++)
        {
            window.MouseWheel(at, new Vector(0, 1));
        }

        Dispatcher.UIThread.RunJobs();
        Assert.True(picture.Width > before * 1.5);
        var now = At(view, window, item);
        Assert.True(Math.Abs(now.X - at.X) < 2 && Math.Abs(now.Y - at.Y) < 2, $"{at} became {now}");

        // Dragging from a point that is not on a box
        var ground = Enumerable.Range(0, 400).Select(i => new Point(120 + (i * 2 % 700), 150 + (i / 10 * 10))).First(point => window.InputHitTest(point) == view.FindControl<Panel>("Ground"));
        var offset = scroller.Offset;
        window.MouseDown(ground, MouseButton.Left);
        window.MouseMove(ground + new Point(-60, -40));
        window.MouseUp(ground + new Point(-60, -40), MouseButton.Left);
        Assert.Equal(offset + new Vector(60, 40), scroller.Offset);
        Assert.Null(panel.Selected);

        view.FindControl<Button>("FitButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.True(scroller.Extent.Width <= scroller.Viewport.Width + 1 && scroller.Extent.Height <= scroller.Viewport.Height + 1);
        window.Close();
    }

    [AvaloniaFact]
    public void The_inspector_goes_below_the_map_where_there_is_no_room_beside_it()
    {
        var app = new TestApp(web: _web);
        var (window, view, panel) = Show(app, 1100, 700);
        var side = view.FindControl<Control>("InspectorSide")!;
        Assert.False(side.IsVisible);
        panel.Selected = Item(panel, "Delve");
        panel.ShowInspectorCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((RegionsSettings.DefaultWidth, false), (side.Bounds.Width, view.FindControl<Border>("SelectedCard")!.IsVisible));
        Assert.True(side.Bounds.X > 700);
        window.Width = 380;
        Dispatcher.UIThread.RunJobs();
        Assert.True(side.Bounds is { X: 0, Y: > 200, Width: 380 }, side.Bounds.ToString());
        panel.CloseInspectorCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(side.IsVisible);
        Assert.True(view.FindControl<Border>("SelectedCard")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void A_small_panel_starts_at_the_selected_region_and_keeps_it_in_view()
    {
        var app = new TestApp();
        var regions = app.Panel<RegionsViewModel>("regions");
        regions.Selected = Item(regions, "The Forge");
        var (window, view, panel) = Show(app, 360, 640);
        AssertInView();
        panel.ShowsInspector = true;
        Dispatcher.UIThread.RunJobs();
        AssertInView();
        window.Close();

        void AssertInView()
        {
            var area = view.FindControl<Panel>("Area")!;
            var box = BoxOf(view, panel.Selected!);
            Assert.True(new Rect(area.Bounds.Size).Contains(new Rect(box.TranslatePoint(default, area)!.Value, box.TranslatePoint(new(box.Width, box.Height), area)!.Value)));
        }
    }

    [AvaloniaFact]
    public void A_region_can_be_found_by_name()
    {
        var app = new TestApp();
        var (window, view, panel) = Show(app, 400, 400);
        panel.SearchText = "delv";
        Assert.Equal(["Delve"], panel.Results.Select(item => item.Name));
        panel.PickCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(("Delve", ""), (panel.Selected?.Name, panel.SearchText));
        var area = view.FindControl<Panel>("Area")!;
        Assert.True(new Rect(area.Bounds.Size).Contains(BoxOf(view, panel.Selected!).TranslatePoint(new Point(80, 20), area)!.Value));
        panel.SearchText = "nowhere at all";
        Assert.True(panel.HasNoResults);
        window.Close();
    }

    private static RegionItem Item(RegionsViewModel panel, string name) => panel.Items.Single(item => item.Name == name);

    private static RegionsViewModel Open(TestApp app)
    {
        var panel = app.Panel<RegionsViewModel>("regions");
        panel.Appear(true);
        app.Time.Advance(5);
        return panel;
    }

    private static (Window Window, RegionsView View, RegionsViewModel Panel) Show(TestApp app, double width, double height)
    {
        var panel = Open(app);
        var view = new RegionsView { DataContext = panel };
        var window = new Window { Width = width, Height = height, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, view, panel);
    }

    private static Button BoxOf(RegionsView view, RegionItem item) => view.GetVisualDescendants().OfType<Button>().Single(box => box.Tag == item);

    private static Point At(RegionsView view, Window window, RegionItem item) => BoxOf(view, item).TranslatePoint(new Point(RegionsView.NodeWidth / 2, RegionsView.NodeHeight / 2), window)!.Value;

    private static void Click(Window window, RegionsView view, RegionItem item)
    {
        window.MouseMove(At(view, window, item));
        window.MouseDown(At(view, window, item), MouseButton.Left);
        window.MouseUp(At(view, window, item), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
