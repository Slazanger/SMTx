using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class SovereigntyPanelTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Theory]
    [InlineData(24.01, TimerUrgency.Normal)]
    [InlineData(24, TimerUrgency.Upcoming)]
    [InlineData(6, TimerUrgency.Upcoming)]
    [InlineData(5.99, TimerUrgency.Soon)]
    [InlineData(1, TimerUrgency.Soon)]
    [InlineData(0.99, TimerUrgency.Imminent)]
    [InlineData(0, TimerUrgency.Active)]
    [InlineData(-3, TimerUrgency.Active)]
    public void The_look_of_a_timer_says_how_soon_it_is(double hours, TimerUrgency expected)
    {
        var now = new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
        Assert.Equal(expected, TimerLook.UrgencyOf(new Campaign(1, FakeNewEden.Next, new(20000696), CampaignKind.SovereigntyHub, now.AddHours(hours), null, null, null), now));
    }

    [Fact]
    public void The_chosen_tab_is_kept_and_asks_for_nothing()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        Assert.Equal((SovereigntyTab.Overview, true), (panel.Tab, panel.IsOverview));
        int asked = _web.Count("");
        var parts = new List<WorldParts>();
        app.World.Changed += parts.Add;

        panel.IsTimers = true;
        panel.IsOverview = false; // sent by the button that is deselected
        Assert.Equal((SovereigntyTab.Timers, SovereigntyTab.Timers), (panel.Tab, app.Settings.Current.Sovereignty.Tab));
        Assert.Equal((asked, 0), (_web.Count(""), parts.Count));

        var again = new TestApp(app.Settings.Current, web: _web);
        Assert.True(again.Panel<SovereigntyViewModel>("sovereignty").IsTimers);
    }

    [Fact]
    public void The_share_of_an_owner_is_of_all_systems_in_the_region()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        Assert.Equal((null, Strings.OwnersNoRegion), (panel.Owners.RegionName, panel.Owners.Missing));

        var delve = app.Maps.Data.Find(FakeNewEden.Claimed)!.Region;
        var systems = app.Maps.Data.Systems.Where(system => system.Region == delve).Select(system => system.Id.Value).ToList();
        var claims = systems.Skip(2).Select((system, i) =>
            $$$"""{"solar_system_id":{{{system}}},"claim":{"alliance":{"alliance_id":{{{(i < 3 ? 99000002 : 99000001)}}},"corporation_id":98000001,"is_capital_system":false} } }""");
        _web.Put("/sovereignty/systems", $$"""{"solar_systems":[{{string.Join(',', claims)}}]}""");
        Zoom(app, delve);
        app.Time.Advance(3600);

        int all = systems.Count;
        Assert.Equal([(99000001L, all - 5), (99000002L, 3)], panel.Owners.All.Select(owner => (owner.Facts.Id, owner.Facts.Count)));
        Assert.Equal([(double)(all - 5) / all, 3.0 / all], panel.Owners.All.Select(owner => owner.Facts.Share));
        Assert.Equal(("Alliances: 2", $"Systems: {all}", null), (panel.Owners.AllianceText, panel.Owners.SystemText, panel.Owners.Missing));
        Assert.Equal($"No known owner: 2 ({WorldText.Percent(2.0 / all)})", panel.Owners.Unclaimed);

        Assert.Equal($"Systems held: {all - 2} of {all}", panel.Owners.HeldText);

        // Rows that have not changed are kept, so that the list is not recreated.
        var before = panel.Owners.All;
        app.Time.Advance(20);
        Assert.Same(before, panel.Owners.All);
    }

    [Fact]
    public void A_map_of_one_region_is_about_that_region()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var delve = app.Maps.Data.Find(FakeNewEden.Claimed)!.Region;
        app.Maps.ShowOnly("map", delve);
        app.Time.Advance(3);
        Assert.Equal(("Delve", 2), (panel.Owners.RegionName, panel.Owners.All.Count));
        Assert.Null(panel.Owners.Whose);
        app.Situation.Take("Example", [new("Example", new(new(new(98000009), null), [], [], []))], false);
        Assert.Equal("Standings: Example", panel.Owners.Whose);
    }

    [Fact]
    public void Countdowns_go_on_without_a_new_list_until_the_fight_runs()
    {
        var app = new TestApp(web: _web);
        PutFights(app, (1, FakeNewEden.Next, "ihub_defense", 1.05, 99000001));
        var panel = Open(app);
        var timer = Assert.Single(panel.Timers.Items);
        Assert.Equal(("1 h 2 min", TimerUrgency.Soon), (timer.Countdown, timer.Urgency));
        app.Time.Advance(4 * 60);
        Assert.Same(timer, panel.Timers.Items[0]);
        Assert.Equal(("59 min", TimerUrgency.Imminent), (timer.Countdown, timer.Urgency));
        app.Time.Advance(60 * 60);
        Assert.Same(timer, panel.Timers.Items[0]);
        Assert.Equal((Strings.CampaignRunning, TimerUrgency.Active, false), (timer.Countdown, timer.Urgency, timer.HasProgress));
    }

    [Fact]
    public void Timers_are_sorted_and_filtered()
    {
        var app = new TestApp(web: _web);
        PutFights(
            app, (1, FakeNewEden.Next, "tcu_defense", 30, 99000001), (2, FakeNewEden.Jita, "ihub_defense", 3, 99000002),
            (3, FakeNewEden.Claimed, "ihub_defense", 0.5, 99000002), (4, FakeNewEden.Tama, "station_freeport", 10, null));
        var panel = Open(app);
        Assert.Equal([3, 2, 4, 1], Shown());
        Assert.Equal([3, 1, 4, 2], In(TimerOrder.Region)); // Delve, The Citadel and The Forge
        Assert.Equal([1, 4, 2, 3], In(TimerOrder.Latest));
        Assert.Equal([1, 3, 2, 4], In(TimerOrder.Defender));
        Assert.Equal([3, 2, 4, 1], In(TimerOrder.Structure));
        Assert.Equal(TimerOrder.Structure, app.Settings.Current.Sovereignty.Order);
        In(TimerOrder.Soonest);

        panel.Timers.Time = panel.Timers.Times.Single(choice => choice.Value == 6);
        Assert.Equal([3, 2], Shown());
        panel.Timers.Region = panel.Timers.Regions.Single(choice => choice.Name == "Delve");
        Assert.Equal([3], Shown());
        Assert.True(panel.Timers.HasFilters);
        panel.Timers.Structure = panel.Timers.Structures.Single(choice => choice.Value == CampaignKind.TerritorialClaimUnit);
        Assert.Equal((0, Strings.TimersAllHidden), (panel.Timers.Items.Count, panel.Timers.Empty));
        Assert.Equal(4, panel.Timers.Next.Count); // the filters do not apply to the overview

        // A selected filter stays available when its fights are over.
        _web.Put("/sovereignty/campaigns", "[]");
        app.Time.Advance(31);
        Assert.Equal(("Delve", Strings.NoCampaigns), (panel.Timers.Region.Name, panel.Timers.Empty));
        panel.Timers.ClearFiltersCommand.Execute(null);
        Assert.Equal((false, Strings.AnyRegion), (panel.Timers.HasFilters, panel.Timers.Region.Name));

        panel.Timers.Region = panel.Timers.Regions.Single(choice => choice.Value.IsOnMap);
        Assert.True(app.Options<SovereigntyOptionsViewModel>("sovereignty").IsRegionOnly);

        long[] In(TimerOrder order)
        {
            panel.Timers.Order = panel.Timers.Orders.Single(choice => choice.Value == order);
            return Shown();
        }

        long[] Shown() => [.. panel.Timers.Items.Select(timer => timer.Facts.Campaign.Id)];
    }

    public static TheoryData<SovereigntyTab, string, double> Sizes => new MatrixTheoryData<SovereigntyTab, string, double>(Enum.GetValues<SovereigntyTab>(), ["en", "de", "ru"], [1, 1.5]);

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public void Everything_fits_at_every_width(SovereigntyTab tab, string language, double textSize)
    {
        var app = new TestApp(web: _web);
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo(language);
        Application.Current!.Resources["ControlContentThemeFontSize"] = 14 * textSize;
        Application.Current.Resources["SmallFontSize"] = 12 * textSize;
        try
        {
            using var panel = new SovereigntyViewModel("sovereignty", app.Live, app.World, app.Situation, app.Maps, app.Navigation, app.Settings, app.Services) { Tab = tab };
            panel.Appear(true);
            Zoom(app, app.Maps.Data.Find(FakeNewEden.Claimed)!.Region);
            app.Situation.Take("Example", [new("Example", new(new(new(98000009), null), [new(99000001, -10)], [], []))], false);
            app.Time.Advance(4);
            Assert.Equal((2, 2, 2), (panel.Owners.All.Count, panel.Timers.Items.Count, panel.Owners.All.Count(owner => owner.Standing is not null)));
            var window = new Window { Width = 240, Height = 500, Content = new SovereigntyView { DataContext = panel } };
            window.Show();
            foreach (int width in new[] { 240, 320, 420, 600, 1000 })
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                var controls = window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible).ToList();
                Assert.All(controls.OfType<ScrollViewer>(), scroll => Assert.True(scroll.Extent.Width <= scroll.Viewport.Width, $"scrolls sideways at {width}"));
                Assert.All(controls.Where(control => control is Button or ComboBox or ProgressBar), control =>
                {
                    double right = control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X;
                    Assert.True(right <= width + 1, $"{control} {control.Name} ends at {right} of {width}");
                });
                Assert.All(controls.OfType<TextBlock>().Where(text => text.Text is "1DQ1-A"), name => Assert.True(name.TextLayout.WidthIncludingTrailingWhitespace >= 40 * textSize, $"the name of the system is cut off at {width}"));
                Assert.All(controls.OfType<Button>().Where(button => button.Classes.Contains("tool")), button => Assert.True(button.Bounds is { Width: >= 26, Height: >= 28 }, $"a button is too small to touch at {width}"));
            }

            window.Close();
        }
        finally
        {
            Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
            Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
            Application.Current.Resources["SmallFontSize"] = 12.0;
        }
    }

    [AvaloniaFact]
    public void The_tabs_and_filters_of_the_view_work()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var view = new SovereigntyView { DataContext = panel };
        var window = new Window { Width = 400, Height = 500, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        view.FindControl<RadioButton>("TimersTab")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((SovereigntyTab.Timers, false, true), (panel.Tab, view.FindControl<Control>("OverviewPage")!.IsVisible, view.FindControl<Control>("TimersPage")!.IsVisible));

        // The choices come and go with the fights, and the box keeps its selection.
        panel.Timers.Region = panel.Timers.Regions.Single(choice => choice.Name == "Delve");
        view.FindControl<Button>("FilterButton")!.Flyout!.ShowAt(view.FindControl<Button>("FilterButton")!);
        Dispatcher.UIThread.RunJobs();
        var box = view.FindControl<ComboBox>("RegionBox")!;
        Assert.Equal(panel.Timers.Region, box.SelectedItem);
        PutFights(app, (5, FakeNewEden.Jita, "ihub_defense", 3, 99000002));
        app.Time.Advance(31);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(("Delve", panel.Timers.Region), (panel.Timers.Region.Name, box.SelectedItem));
        window.Close();
    }

    [Fact]
    public void Owners_are_sorted_and_filtered_by_standings()
    {
        var app = new TestApp(web: _web);
        var panel = OpenDelve(app);
        Assert.Equal([99000001, 99000002, 99000003], Shown());
        Assert.Equal([99000003, 99000002, 99000001], In(OwnerOrder.FewestSystems));
        Assert.Equal([99000001, 99000002, 99000003], In(OwnerOrder.Name)); // the name of the last one is "unknown"
        Assert.Equal([99000002, 99000003, 99000001], In(OwnerOrder.Standings)); // good, no contact, terrible
        Assert.Equal(OwnerOrder.Standings, app.Settings.Current.Sovereignty.Owners);
        Assert.Equal([99000001, 99000002, 99000003], panel.Owners.Top.Select(owner => owner.Facts.Id)); // the overview has its own order
        Assert.Equal([true, false, true], panel.Owners.Shown.Select(owner => owner.HasStandingColour));

        panel.Owners.OnlyStanding = panel.Owners.StandingChoices.Single(choice => choice.Value == StandingLevel.Terrible);
        Assert.Equal([99000001], Shown());
        panel.Owners.OnlyStanding = panel.Owners.StandingChoices.Single(choice => choice.Value == StandingLevel.Bad);
        Assert.Equal((0, Strings.OwnersAllHidden, true), (panel.Owners.Shown.Count, panel.Owners.AllHidden, panel.Owners.HasFilter));

        // Without standings there is nothing to filter by.
        app.Situation.Take("Example", [], false);
        Assert.Equal((3, false, null), (panel.Owners.Shown.Count, panel.Owners.HasFilter, panel.Owners.AllHidden));

        long[] In(OwnerOrder order)
        {
            panel.Owners.Order = panel.Owners.Orders.Single(choice => choice.Value == order);
            return Shown();
        }

        long[] Shown() => [.. panel.Owners.Shown.Select(owner => owner.Facts.Id)];
    }

    [Fact]
    public void Highlighting_an_owner_is_not_the_same_as_leaving_only_them()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        var panel = OpenDelve(app);
        var owner = panel.Owners.Shown[1];

        // Selecting an owner does not change what the map shows.
        var background = map.Background;
        panel.Owners.Selected = owner;
        Assert.Equal((background, 99000002L), (map.Background, app.Maps.HighlightedOwner));

        owner.Highlight.Execute(null);
        Assert.Equal((BackgroundKind.Owner, null), (map.Background.Value, map.PickedOwner));
        var marks = map.Navigator.MapValues.Background;
        Assert.Equal(panel.Owners.All.Sum(other => other.Facts.Count), marks.Length);
        Assert.Equal(owner.Facts.Count, marks.Count(mark => mark.Colour.Alpha == marks.Max(other => other.Colour.Alpha)));
        Assert.Equal(2, marks.Select(mark => mark.Colour.Alpha).Distinct().Count());

        // The filter hides the other owners, and highlighting brings them back.
        owner.Pick.Execute(null);
        Assert.Equal(owner.Facts.Count, map.Navigator.MapValues.Background.Length);
        owner.Highlight.Execute(null);
        Assert.Equal((null, marks.Length), (map.PickedOwner, map.Navigator.MapValues.Background.Length));

        // The highlight disappears with the panel and comes back with it.
        panel.Appear(false);
        Assert.Single(map.Navigator.MapValues.Background.Select(mark => mark.Colour.Alpha).Distinct());
        panel.Appear(true);
        Assert.Equal(99000002, app.Maps.HighlightedOwner);
        owner.Highlight.Execute(null);
        Assert.Equal((null, null), (panel.Owners.Selected, app.Maps.HighlightedOwner));

        // An owner selected in a map's key stays selected when the panel closes.
        panel.Owners.Selected = owner;
        app.Maps.HighlightOwner(99000001);
        Assert.Null(panel.Owners.Selected);
        panel.Appear(false);
        panel.Appear(true);
        Assert.Equal(99000001, app.Maps.HighlightedOwner);

        panel.Owners.Selected = owner;
        Zoom(app, app.Maps.Data.Find(FakeNewEden.Jita)!.Region);
        app.Time.Advance(2);
        Assert.Null(app.Maps.HighlightedOwner);
    }

    [AvaloniaFact]
    public void Owners_have_their_logos_without_a_new_list()
    {
        byte[] flag = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        var app = new TestApp(web: _web);
        var panel = OpenDelve(app);
        Assert.All(panel.Owners.All, owner => Assert.Null(owner.Logo));
        Assert.Equal(1, _web.Count("/alliances/99000001/logo"));

        // A failed request is repeated after a while, but only while the panel is visible.
        var before = panel.Owners.All;
        _web.Put("/alliances/99000001/logo?size=64", _ => new(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(flag) });
        app.Time.Advance(11 * 60);
        Assert.Same(before, panel.Owners.All);
        Assert.Equal(flag, panel.Owners.All[0].Logo);
        Assert.Null(panel.Owners.All[1].Logo);

        panel.IsOwnership = true;
        var window = new Window { Width = 340, Height = 400, Content = new SovereigntyView { DataContext = panel } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var images = window.GetVisualDescendants().OfType<Image>().Where(image => image.IsEffectivelyVisible).ToList();
        Assert.Equal([true, false, false], images.Select(image => image.Source is not null));
        window.Close();
    }

    [AvaloniaFact]
    public void The_view_keeps_the_selected_owner_and_makes_only_the_rows_in_view()
    {
        var app = new TestApp(web: _web);
        PutFights(app, [.. Enumerable.Range(1, 200).Select(i => ((long)i, FakeNewEden.Next, "ihub_defense", (double)i, (long?)99000001))]);
        var panel = OpenDelve(app);
        var view = new SovereigntyView { DataContext = panel };
        var window = new Window { Width = 340, Height = 400, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        // More space shows more timers. They are the same items as in the list.
        int few = panel.Timers.Next.Count;
        window.Height = 1000;
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(panel.Timers.Next.Count, few + 1, 12);
        Assert.All(panel.Timers.Next.Zip(panel.Timers.Items), pair => Assert.Same(pair.First, pair.Second));

        // The overview and the tab select the same owner, even if one of them does not list every owner.
        var top = view.FindControl<OwnerTable>("TopOwnerTable")!.FindControl<ListBox>("List")!;
        top.SelectedIndex = 0;
        Assert.Equal((99000001L, panel.Owners.All[0]), (app.Maps.HighlightedOwner, panel.Owners.Selected));
        panel.IsOwnership = true;
        Dispatcher.UIThread.RunJobs();
        panel.Owners.OnlyStanding = panel.Owners.StandingChoices.Single(choice => choice.Value == StandingLevel.Good);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((99000001L, 0), (app.Maps.HighlightedOwner, top.SelectedIndex));
        panel.Owners.OnlyStanding = panel.Owners.StandingChoices[0];
        Dispatcher.UIThread.RunJobs();
        var list = view.FindControl<OwnerTable>("OwnerTable")!.FindControl<ListBox>("List")!;
        list.SelectedIndex = 1;
        Assert.Equal(99000002, app.Maps.HighlightedOwner);
        panel.Owners.Order = panel.Owners.Orders.Single(choice => choice.Value == OwnerOrder.Standings);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((0, 99000002L), (list.SelectedIndex, app.Maps.HighlightedOwner));

        panel.IsTimers = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(200, panel.Timers.Items.Count);
        Assert.InRange(view.FindControl<TimerList>("TimerList")!.GetVisualDescendants().OfType<TimerRow>().Count(), 5, 40);
        window.Close();
    }

    /// <summary>Delve with three owners: a friend, an enemy and one that is not a contact.</summary>
    private SovereigntyViewModel OpenDelve(TestApp app)
    {
        var delve = app.Maps.Data.Find(FakeNewEden.Claimed)!.Region;
        var claims = app.Maps.Data.Systems.Where(system => system.Region == delve).Select((system, i) =>
            $$$"""{"solar_system_id":{{{system.Id.Value}}},"claim":{"alliance":{"alliance_id":{{{(i < 3 ? 99000003 : i < 10 ? 99000002 : 99000001)}}},"corporation_id":98000001,"is_capital_system":false} } }""");
        _web.Put("/sovereignty/systems", $$"""{"solar_systems":[{{string.Join(',', claims)}}]}""");
        Zoom(app, delve);
        var panel = Open(app);
        app.Situation.Take("Example", [new("Example", new(new(new(98000009), null), [new(99000001, -10), new(99000002, 5)], [], []))], false);
        return panel;
    }

    private static SovereigntyViewModel Open(TestApp app)
    {
        var panel = app.Panel<SovereigntyViewModel>("sovereignty");
        panel.Appear(true);
        app.Time.Advance(3);
        return panel;
    }

    private static void Zoom(TestApp app, RegionId region)
    {
        app.Maps.Map("map").Resize(new(800, 600));
        app.Maps.Map("map").ShowRegion(region, animate: false);
    }

    private void PutFights(TestApp app, params (long Id, SystemId System, string Kind, double Hours, long? Defender)[] fights) =>
        _web.Put("/sovereignty/campaigns", $"[{string.Join(',', fights.Select(fight => FormattableString.Invariant(
            $$"""{"campaign_id":{{fight.Id}},"solar_system_id":{{fight.System.Value}},"constellation_id":20000696,"event_type":"{{fight.Kind}}","start_time":"{{app.Time.GetUtcNow().AddHours(fight.Hours):yyyy-MM-ddTHH:mm:ssZ}}"{{(fight.Defender is { } defender ? $",\"defender_id\":{defender}" : "")}}}""")))}]");
}
