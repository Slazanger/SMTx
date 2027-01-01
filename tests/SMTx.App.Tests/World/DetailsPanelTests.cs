using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Details;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

/// <summary>The details panel for the selected system.</summary>
public sealed class DetailsPanelTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void The_chosen_tab_and_open_sections_are_kept_and_ask_for_nothing()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        Assert.Equal((DetailsTab.Overview, true), (panel.Tab, panel.IsOverview));
        int asked = _web.Count("");
        var (facts, metrics, neighbours) = (panel.Facts.All, panel.Hour.Metrics, panel.Facts.Neighbours);

        foreach (var tab in Enum.GetValues<DetailsTab>())
        {
            panel.Tab = tab;
            Assert.Equal(tab, panel.Tab);
        }

        panel.IsActivity = true;
        panel.IsDetails = false; // sent by the button that is deselected
        (panel.ShowsAdvanced, panel.ShowsSeveral) = (true, true);
        Assert.Equal(asked, _web.Count(""));
        Assert.Equal((facts, metrics, neighbours), (panel.Facts.All, panel.Hour.Metrics, panel.Facts.Neighbours)); // the same list instances, not just equal ones

        var again = new TestApp(app.Settings.Current).Panel<DetailsViewModel>("details");
        Assert.Equal((true, true, true), (again.IsActivity, again.ShowsAdvanced, again.ShowsSeveral));
    }

    [Fact]
    public void The_numbers_say_which_hour_they_are_from()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        Assert.Equal(["Jumps: 2,000", "Ship losses: 12", "Pod losses: 3", "NPC kills: 40"], panel.Hour.Metrics.Select(metric => metric.ToString()));
        Assert.Contains("(EVE time)", panel.Hour.Time, StringComparison.Ordinal);
        Assert.Null(panel.Hour.Missing);
    }

    [Fact]
    public void Without_internet_nothing_is_made_up()
    {
        var app = new TestApp();
        var panel = Open(app);
        Assert.Empty(panel.Hour.Metrics);
        Assert.Equal((null, Strings.ValueNoInternet, null), (panel.Hour.Time, panel.Hour.Missing, panel.Facts.Owner));
        Assert.Equal(Strings.ValueNoInternet, Value(panel.Facts.Summary, Strings.BackgroundOwner));
    }

    [Fact]
    public void An_owner_that_is_missing_is_said_to_be_unknown()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        app.Navigation.Select(FakeNewEden.Perimeter);
        Assert.Equal((null, Strings.OwnerNotKnown), (panel.Facts.Owner, Value(panel.Facts.Summary, Strings.BackgroundOwner)));
        app.Navigation.Select(FakeNewEden.Claimed);
        _ = panel.Facts.Owner; // requests the name
        app.Time.Advance(2);
        Assert.Equal("Sov owner: Example Alliance", panel.Facts.Owner);
        app.Navigation.Select(app.Maps.Data.Systems.First(system => app.Maps.Data[system.Region].Faction is null).Id);
        Assert.Equal(Strings.FactionNone, Value(panel.Facts.Summary, Strings.Faction));
    }

    [Fact]
    public void Another_system_changes_every_tab()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var told = new List<string?>();
        panel.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        app.Navigation.Select(FakeNewEden.Claimed);
        Assert.Contains("", told);
        Assert.Equal(("1DQ1-A", "Delve", "Nullsec", "1,540"), (panel.Name, panel.Region, panel.SecurityName, panel.Hour.Metrics[3].Value));
        Assert.Equal("30004759", Value(panel.Facts.All, Strings.SystemNumber));
        Assert.Contains(panel.Facts.Neighbours, neighbour => neighbour.Name == app.Maps.Data[FakeNewEden.Next].Name.English);
        Assert.Equal(panel.Facts.Neighbours.Count.ToString(CultureInfo.InvariantCulture), panel.Facts.NeighbourCount);
    }

    [Fact]
    public async Task The_news_is_made_once_for_all_lists_and_again_after_a_change()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        app.Navigation.Select(FakeNewEden.Claimed);
        var news = panel.News;
        Assert.NotEmpty(news.Events);
        Assert.All(news.Events, fact => Assert.Contains(news.All, other => ReferenceEquals(fact, other)));

        int told = 0;
        news.PropertyChanged += (_, _) => told++;
        panel.Appear(false);
        app.Services.Clipboard = "AAA-111\tCosmic Signature\tWormhole\tUnstable Wormhole\t100.0%\t4.21 AU";
        await app.Scans.PasteAsync();
        Assert.Equal(0, told); // the panel is not visible
        Assert.Contains(news.All, fact => fact.Label == Strings.PanelSignatures);
        panel.Appear(true);
        Assert.Equal(1, told);
    }

    [Fact]
    public void A_gate_selects_its_system_and_only_the_button_moves_the_map()
    {
        var app = new TestApp();
        var panel = Open(app);
        int moved = 0;
        app.Navigation.SystemRequested += _ => moved++;
        panel.Facts.Neighbours.Single(neighbour => neighbour.Name == "Perimeter").Select.Execute(null);
        Assert.Equal((FakeNewEden.Perimeter, 0), (app.Navigation.Selected, moved));
        panel.Facts.Neighbours.Single(neighbour => neighbour.Name == "Jita").Show.Execute(null);
        Assert.Equal((FakeNewEden.Jita, 1), (app.Navigation.Selected, moved));
    }

    [Fact]
    public void What_is_avoided_stays_marked_until_it_is_turned_off()
    {
        var app = new TestApp();
        var actions = Open(app).Actions;
        var told = new List<string?>();
        actions.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        actions.AvoidRegionCommand.Execute(null);
        actions.ToggleReachCommand.Execute(null);
        Assert.Equal((false, false, true, true), (actions.AvoidsSystem, actions.AvoidsConstellation, actions.AvoidsRegion, actions.ShowsReach));
        Assert.Contains(nameof(actions.AvoidsRegion), told);
        app.Navigation.Select(FakeNewEden.Tama);
        Assert.Equal((false, false), (actions.AvoidsRegion, actions.ShowsReach));
        app.Navigation.Select(FakeNewEden.Perimeter);
        Assert.True(actions.AvoidsRegion);
        actions.AvoidRegionCommand.Execute(null);
        Assert.False(actions.AvoidsRegion);
    }

    [Fact]
    public void Commands_go_to_the_character_that_is_named()
    {
        using var session = new LiveSession();
        var (app, panel) = (session.App, Open(session.App));
        app.Navigation.Select(FakeNewEden.Tama);
        Assert.Equal($"For character: {FakeLogs.Pilot}", panel.Route.ForWhom);
        Assert.False(panel.Route.HasRoute);
        Assert.Equal("Jita", Value(panel.Route.Facts, Strings.CurrentSystem));

        panel.Actions.SetDestinationCommand.Execute(null);
        Assert.Equal(("Tama", app.Travel.Routes.Route.Jumps.ToString(CultureInfo.InvariantCulture)), (Value(panel.Route.Facts, Strings.CharacterDestination), Value(panel.Route.Facts, Strings.ValueTravel)));

        // Looking at another system does not change the character. Only the box changes who the commands are for.
        app.Navigation.Select(FakeNewEden.Claimed);
        Assert.Equal(FakeLogs.Pilot, session.Live.ActiveCharacter!.Name);
        panel.Characters.Selected = panel.Characters.Choices.Single(choice => choice.Name == FakeLogs.Other);
        Assert.Equal(($"For character: {FakeLogs.Other}", false, "Amarr"), (panel.Route.ForWhom, panel.Route.HasRoute, Value(panel.Route.Facts, Strings.CurrentSystem)));
    }

    [Fact]
    public async Task Values_can_be_copied()
    {
        var app = new TestApp();
        var panel = Open(app);
        var number = panel.Facts.All.Single(fact => fact.Label == Strings.SystemNumber);
        await panel.CopyCommand.ExecuteAsync(number.Copy);
        Assert.Equal("30000142", app.Services.Copied);
        Assert.Contains(Strings.SystemNumber, number.CopyText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void The_view_shows_one_tab_and_its_menu_has_working_commands()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var view = new DetailsView { DataContext = panel };
        var window = new Window { Width = 380, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        string[] pages = ["OverviewPage", "NavigationPage", "ActivityPage", "DetailsPage"];
        foreach (string page in pages)
        {
            view.FindControl<RadioButton>(page.Replace("Page", "Tab", StringComparison.Ordinal))!.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([page], pages.Where(name => view.FindControl<Control>(name)!.IsVisible));
        }

        var more = view.FindControl<Button>("MoreButton")!;
        var menu = (MenuFlyout)more.Flyout!;
        menu.ShowAt(more);
        Dispatcher.UIThread.RunJobs();
        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal(9, items.Count);
        Assert.All(items, item => Assert.True(item.Command?.CanExecute(null) == true && item.Header is string { Length: > 0 }));
        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void Room_is_used_and_missing_room_is_made_up_for()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var view = new DetailsView { DataContext = panel };
        var window = new Window { Width = 800, Height = 600, Content = view };
        window.Show();
        Assert.Equal((true, 4, 4), Look(800));
        Assert.Equal((false, 2, 2), Look(360));
        Assert.Equal((false, 1, 2), Look(250));
        window.Close();

        (bool IsBeside, int Commands, int Tiles) Look(int width)
        {
            window.Width = width;
            Dispatcher.UIThread.RunJobs();
            var (summary, gates) = (view.FindControl<Control>("SummaryList")!, view.FindControl<Control>("NeighbourList")!);
            return (gates.TranslatePoint(default, view)!.Value.X > summary.TranslatePoint(default, view)!.Value.X, view.FindControl<Avalonia.Controls.Primitives.UniformGrid>("RouteButtons")!.Columns, view.FindControl<MetricTiles>("OverviewTiles")!.Columns);
        }
    }

    [AvaloniaFact]
    public void Rows_stay_the_same_controls_when_nothing_new_is_known()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var view = new DetailsView { DataContext = panel };
        var window = new Window { Width = 380, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var before = view.FindControl<ItemsControl>("SummaryList")!.GetRealizedContainers().ToList();
        Assert.NotEmpty(before);
        app.Time.Advance(20);
        panel.Tab = DetailsTab.Activity;
        Dispatcher.UIThread.RunJobs();
        panel.Tab = DetailsTab.Overview;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(before, view.FindControl<ItemsControl>("SummaryList")!.GetRealizedContainers());
        window.Close();
    }

    [AvaloniaFact]
    public void A_station_opens_to_show_its_services_and_stays_open_when_nothing_new_is_known()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        panel.Tab = DetailsTab.Details;
        var window = new Window { Width = 380, Height = 600, Content = new DetailsView { DataContext = panel } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var list = ((Control)window.Content).FindControl<ItemsControl>("StationRows")!;
        var row = list.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().First();
        string services = panel.Facts.Stations[0].Services;
        Assert.False(Services().IsVisible);

        row.IsChecked = true;
        app.Time.Advance(20);
        panel.Tab = DetailsTab.Overview;
        Dispatcher.UIThread.RunJobs();
        panel.Tab = DetailsTab.Details;
        Dispatcher.UIThread.RunJobs();
        Assert.True(Services().IsEffectivelyVisible);
        Assert.Single(list.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>(), button => button.IsChecked == true);
        window.Close();

        TextBlock Services() => row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == services);
    }

    public static TheoryData<DetailsTab, string, double> Sizes => new MatrixTheoryData<DetailsTab, string, double>(Enum.GetValues<DetailsTab>(), ["en", "de", "ru"], [1, 1.5]);

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public void Everything_fits_at_every_width(DetailsTab tab, string language, double textSize)
    {
        using var session = new LiveSession(_web, new AppSettings { Details = new(tab, true, true), Bookmarks = [new(FakeNewEden.Claimed.Value)] });
        var app = session.App;
        Strings.Culture = CultureInfo.GetCultureInfo(language);
        Application.Current!.Resources["ControlContentThemeFontSize"] = 14 * textSize;
        Application.Current.Resources["SmallFontSize"] = 12 * textSize;
        Application.Current.Resources["LargeFontSize"] = 20 * textSize;
        try
        {
            var panel = Open(app);
            app.Navigation.Select(FakeNewEden.Claimed);
            panel.Actions.SetDestinationCommand.Execute(null);
            session.Say("1DQ1-A +3");
            app.Time.Advance(2);
            var window = new Window { Width = 240, Height = 500, Content = new DetailsView { DataContext = panel } };
            window.Show();
            foreach (int width in new[] { 240, 280, 320, 420, 600, 1000 })
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                var controls = window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible).ToList();
                Assert.All(controls.OfType<ScrollViewer>(), scroll => Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, $"scrolls sideways at {width}"));
                Assert.All(controls.Where(control => control is Button or ComboBox or Border { Classes: ["tile"] }), control =>
                {
                    double right = control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X;
                    Assert.True(right <= width + 1, $"{control} {control.Name} ends at {right} of {width}");
                });
                var commands = controls.OfType<Button>().Where(button => button.Classes.Contains("tool") || button.Classes.Contains("action") || button.Classes.Contains("section")).ToList();
                Assert.True(commands.Count >= 5);
                Assert.All(commands, button => Assert.True(button.Bounds is { Width: >= 26, Height: >= 28 }, $"a button is too small to touch at {width}"));
                Assert.All(commands.Where(button => button.Classes.Contains("tool")), button => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(button)), $"{button.Name} has no name"));
            }

            window.Close();
        }
        finally
        {
            Strings.Culture = CultureInfo.GetCultureInfo("en");
            Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
            Application.Current.Resources["SmallFontSize"] = 12.0;
            Application.Current.Resources["LargeFontSize"] = 20.0;
        }
    }

    private static string Value(IReadOnlyList<Fact> facts, string label) => facts.Single(fact => fact.Label == label).Value;

    private static DetailsViewModel Open(TestApp app)
    {
        var panel = app.Panel<DetailsViewModel>("details");
        panel.Appear(true);
        app.Navigation.Select(FakeNewEden.Jita);
        app.Time.Advance(2);
        _ = (panel.News.All, panel.Facts.Summary); // requests the names
        app.Time.Advance(2);
        return panel;
    }
}
