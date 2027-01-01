using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.World;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class ConflictsPanelTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void The_chosen_tab_is_kept_and_asks_for_nothing()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        Assert.Equal((ConflictTab.Overview, true), (panel.Tab, panel.IsOverview));
        int asked = _web.Count("");
        var (incursions, storms) = (panel.Incursions.Items, panel.Storms.Items);

        panel.IsStorms = true;
        panel.IsOverview = false; // sent by the button that is deselected
        Assert.Equal((ConflictTab.Storms, ConflictTab.Storms), (panel.Tab, app.Settings.Current.Conflicts.Tab));
        panel.TabChoice = panel.Tabs.Single(choice => choice.Value == ConflictTab.War);
        Assert.Equal((true, false), (panel.IsWar, panel.IsStorms));
        Assert.Equal(asked, _web.Count(""));
        Assert.Same(incursions, panel.Incursions.Items);
        Assert.Same(storms, panel.Storms.Items);

        Assert.True(new TestApp(app.Settings.Current, web: _web).Panel<ConflictsViewModel>("conflicts").IsWar);
        string json = System.Text.Json.JsonSerializer.Serialize(app.Settings.Current, SettingsJson.Default.AppSettings);
        Assert.Equal(app.Settings.Current.Conflicts, System.Text.Json.JsonSerializer.Deserialize(json, SettingsJson.Default.AppSettings)!.Conflicts);
    }

    [Fact]
    public void The_overview_counts_what_there_is()
    {
        var app = new TestApp(web: _web);
        PutStorms(app, ("electric_a", FakeNewEden.Jita, 1), ("electric_b", FakeNewEden.Tama, 2), ("gamma_a", FakeNewEden.Claimed, 3));
        var panel = app.Panel<ConflictsViewModel>("conflicts");
        panel.Appear(true);
        Assert.All(panel.Summaries, summary => Assert.Equal(("–", Strings.ValueWaiting), (summary.Count, summary.Text)));
        app.Time.Advance(3);
        Assert.Equal(
            [("1", "Mobilising: 1"), ("1", app.Maps.Name(new FactionId(500011))), ("3", "Electrical: 2 · Gamma: 1"), ("1", "Frontline: 0 · Contested: 1")],
            panel.Summaries.Select(summary => (summary.Count, summary.Text)));
        panel.OpenCommand.Execute(panel.Summaries[1].Tab);
        Assert.True(panel.IsInsurgencies);

        _web.Put("/incursions", "[]");
        app.Time.Advance(400);
        Assert.Equal(("0", Strings.NothingNow, Strings.NothingNow), (panel.Summaries[0].Count, panel.Summaries[0].Text, panel.Incursions.None));

        var offline = new TestApp();
        var alone = Open(offline);
        Assert.All(alone.Summaries, summary => Assert.Equal(("–", Strings.ValueNoInternet), (summary.Count, summary.Text)));
        Assert.Equal(Strings.ValueNoInternet, alone.Nearby.None);
    }

    [Fact]
    public void Near_is_what_the_active_character_can_reach()
    {
        using var session = new LiveSession(_web);
        PutStorms(session.App, ("electric_a", FakeNewEden.Claimed, 1), ("exotic_a", FakeNewEden.Perimeter, 1));
        var panel = Open(session.App);
        int tama = session.Live.JumpsBetween(FakeNewEden.Jita, FakeNewEden.Tama)!.Value, delve = session.Live.JumpsBetween(FakeNewEden.Jita, FakeNewEden.Claimed)!.Value;
        Assert.True(tama <= 10 && delve > 10);

        // The distance to an incursion is to its nearest system, not its staging system.
        Assert.Equal((0, 1, tama, tama, delve), (panel.Incursions.Items[0].Jumps, panel.Storms.Items.Single(storm => storm.System == FakeNewEden.Perimeter).Jumps, panel.Insurgencies.Items[0].Jumps, panel.War.Contested[0].Jumps, panel.Nearby.Items[^1].Jumps));
        Assert.Equal(5, panel.Nearby.Items.Count);
        Assert.Equal(panel.Nearby.Items.Select(item => item.Jumps).Order(), panel.Nearby.Items.Select(item => item.Jumps));
        Assert.Equal(4, In(NearbyArea.TenJumps));
        Assert.Equal(tama <= 5 ? 4 : 2, In(NearbyArea.FiveJumps));
        Assert.Equal(2, In(NearbyArea.Region));
        Assert.Equal(NearbyArea.Region, session.App.Settings.Current.Conflicts.Nearby);

        // The other character is in Amarr. The rows stay the same, and only the distances change.
        var storm = panel.Storms.Items[0];
        int? before = storm.Jumps;
        session.Live.Activate(FakeLogs.Other);
        Assert.Same(storm, panel.Storms.Items[0]);
        Assert.NotEqual(before, storm.Jumps);
        Assert.Equal((0, Strings.NearbyNone), (panel.Nearby.Items.Count, panel.Nearby.None));

        int In(NearbyArea area)
        {
            panel.Nearby.Area = panel.Nearby.Areas.Single(choice => choice.Value == area);
            return panel.Nearby.Items.Count;
        }
    }

    [Fact]
    public void Without_a_character_nothing_has_a_distance_and_nothing_is_left_out()
    {
        var app = new TestApp(new AppSettings { Conflicts = new(Nearby: NearbyArea.FiveJumps) }, web: _web);
        var panel = Open(app);
        Assert.Equal((false, 3), (panel.Nearby.HasPlace, panel.Nearby.Items.Count));
        Assert.All(panel.Nearby.Items, item => Assert.Equal((null, null), (item.Jumps, item.Distance)));
    }

    [Fact]
    public void Incursions_and_insurgencies_say_what_the_servers_say()
    {
        var app = new TestApp(web: _web);
        var panel = Open(app);
        var incursion = panel.Incursions.Items[0];
        Assert.Equal(("Mobilising", 0.35, WorldText.Percent(0.35), "Staging: Perimeter", true), (incursion.State, incursion.Influence, incursion.InfluenceText, incursion.Staging, incursion.HasBoss));
        Assert.Equal("Kimotoro · The Forge\nMobilising · influence 35% · staging in Perimeter · boss present", incursion.Summary.Replace("35 %", "35%", StringComparison.Ordinal));

        var insurgency = panel.Insurgencies.Items[0];
        Assert.Equal((new InsurgencyProgress(0, 3), new InsurgencyProgress(0, 4)), (insurgency.Corruption, insurgency.Suppression));
        Assert.Equal("0 / 3 systems", insurgency.Corruption.Text);

        string At(int stage, int goal) => $$"""
            [{"campaignId":70,"corruptionThresHold":{{goal}},"suppressionThresHold":4,"startDateTime":"2026-12-20T11:00:00Z","endDateTime":null,"pirateFactionId":500011,"originSolarSystem":{"id":30002813},
              "insurgencies":[{"corruptionPercentage":100,"corruptionState":{{stage}},"suppressionPercentage":10,"suppressionState":0,"solarSystem":{"id":30002813} },
                              {"corruptionPercentage":100,"corruptionState":5,"suppressionPercentage":10,"suppressionState":0,"solarSystem":{"id":30000142} }]}]
            """;
        _web.Put("https://www.eveonline.com/api/warzone/insurgency", At(5, 3));
        app.Time.Advance(3600);
        Assert.Equal((2, 3, 2.0 / 3), (panel.Insurgencies.Items[0].Corruption.Count, panel.Insurgencies.Items[0].Corruption.Goal, panel.Insurgencies.Items[0].Corruption.Part));
        Assert.Contains("Fully corrupted: 2 of 3 needed", panel.Insurgencies.Items[0].Summary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2, 0, false, 0, "Systems: 2")]
    [InlineData(5, 3, true, 1, "5 / 3 systems")]
    [InlineData(0, 12, true, 0, "0 / 12 systems")]
    public void Progress_without_a_goal_is_no_part_of_it(int count, int goal, bool hasGoal, double part, string text)
    {
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
        var progress = new InsurgencyProgress(count, goal);
        Assert.Equal((hasGoal, part, text), (progress.HasGoal, progress.Part, progress.Text));
    }

    [Fact]
    public void Storms_are_sorted_filtered_and_get_older_without_a_new_list()
    {
        var app = new TestApp(web: _web);
        PutStorms(app, ("plasma_a", FakeNewEden.Tama, 30), ("electric_a", FakeNewEden.Jita, 1.5), ("gamma_a", FakeNewEden.Claimed, 50), ("electric_b", FakeNewEden.Next, 0));
        var panel = Open(app);
        Assert.Equal([FakeNewEden.Claimed, FakeNewEden.Tama, FakeNewEden.Jita, FakeNewEden.Next], Shown());
        Assert.Equal([FakeNewEden.Next, FakeNewEden.Jita, FakeNewEden.Tama, FakeNewEden.Claimed], In(StormOrder.Newest));
        Assert.Equal([FakeNewEden.Claimed, FakeNewEden.Next, FakeNewEden.Tama, FakeNewEden.Jita], In(StormOrder.Region)); // Delve, The Citadel, The Forge
        Assert.Equal([FakeNewEden.Jita, FakeNewEden.Next, FakeNewEden.Claimed, FakeNewEden.Tama], In(StormOrder.Kind));
        Assert.Equal(panel.Storms.Items.Select(storm => storm.Name).Order(StringComparer.CurrentCultureIgnoreCase), In(StormOrder.System).Select(system => app.Maps.Name(system)));
        In(StormOrder.Longest);

        var (list, jita) = (panel.Storms.Items, panel.Storms.Items[2]);
        Assert.Equal("1 h 30 min", jita.Length);
        int told = 0;
        jita.PropertyChanged += (_, e) => told += e.PropertyName == nameof(StormItem.Length) ? 1 : 0;
        app.Time.Advance(120);
        Assert.Equal(("1 h 32 min", 2), (jita.Length, told)); // not every second
        app.Time.Advance(3 * 3600);
        Assert.Equal("4 h 32 min", jita.Length);
        Assert.Same(list, panel.Storms.Items);

        panel.Storms.Kind = panel.Storms.Kinds.Single(choice => choice.Value == StormKind.Electric);
        Assert.Equal([FakeNewEden.Jita, FakeNewEden.Next], Shown());
        panel.Storms.Region = panel.Storms.Regions.Single(choice => choice.Name == "Delve");
        Assert.Equal([FakeNewEden.Next], Shown());
        panel.Storms.Kind = panel.Storms.Kinds.Single(choice => choice.Value == StormKind.Plasma);
        Assert.Equal((0, Strings.ConflictsAllHidden, true), (panel.Storms.Items.Count, panel.Storms.None, panel.Storms.HasFilters));
        Assert.Equal("4", panel.Summaries[2].Count); // filters do not apply to the overview
        panel.Storms.ClearFiltersCommand.Execute(null);
        Assert.Equal((4, null, false, Strings.AnyRegion), (panel.Storms.Items.Count, panel.Storms.None, panel.Storms.HasFilters, panel.Storms.Region.Name));

        SystemId[] In(StormOrder order)
        {
            panel.Storms.Order = panel.Storms.Orders.Single(choice => choice.Value == order);
            return Shown();
        }

        SystemId[] Shown() => [.. panel.Storms.Items.Select(storm => storm.System)];
    }

    [Fact]
    public void Contested_systems_are_sorted_and_filtered_and_all_of_them_count()
    {
        var app = new TestApp(web: _web);
        PutWar(app, 40);
        var panel = Open(app);
        Assert.Equal((2, 39), (panel.War.Militias.Count, panel.War.Contested.Count)); // one has no victory points
        Assert.Equal(40, panel.War.Militias.Sum(militia => militia.Facts.Count));
        Assert.Equal(panel.War.Contested.Select(system => system.Progress).OrderDescending(), panel.War.Contested.Select(system => system.Progress));
        Assert.Equal((true, 1.0), (panel.War.Contested[0].IsVulnerable, panel.War.Contested[0].Progress));
        In(ContestedOrder.LeastContested);
        Assert.Equal(panel.War.Contested.Select(system => system.Progress).Order(), panel.War.Contested.Select(system => system.Progress));
        In(ContestedOrder.Faction);
        Assert.Equal([FactionWar.Caldari, FactionWar.Gallente], panel.War.Contested.Select(system => system.War.Occupier).Distinct());

        panel.War.Faction = panel.War.Factions.Single(choice => choice.Value == FactionWar.Gallente);
        Assert.All(panel.War.Contested, system => Assert.Equal(FactionWar.Gallente, system.War.Occupier));
        Assert.Equal(19, panel.War.Contested.Count);

        // Only the system that changed is recreated.
        var before = panel.War.Contested;
        PutWar(app, 40, changed: 1);
        app.Time.Advance(3600);
        Assert.Single(panel.War.Contested.Except(before));
        Assert.Equal(FactionWar.Gallente, panel.War.Faction.Value);

        void In(ContestedOrder order) => panel.War.Order = panel.War.Orders.Single(choice => choice.Value == order);
    }

    [AvaloniaFact]
    public void Factions_have_their_logos_without_a_new_list()
    {
        byte[] flag = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        var app = new TestApp(web: _web);
        PutWar(app, 40);
        string address = $"/corporations/{FactionWar.Gallente}/logo";
        _web.Put(address + "?size=64", _ => new(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(flag) });
        var panel = Open(app);
        var before = panel.War.Militias;
        app.Time.Advance(2);
        Assert.Same(before, panel.War.Militias);
        Assert.Equal(1, _web.Count(address));
        Assert.All(panel.War.Militias, militia => Assert.Equal(militia.Facts.Faction == FactionWar.Gallente ? flag : null, militia.Logo));

        panel.Tab = ConflictTab.War;
        var window = new Window { Width = 420, Height = 400, Content = new ConflictsView { DataContext = panel } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var images = window.GetVisualDescendants().OfType<Image>().Where(image => image.IsEffectivelyVisible).ToList();
        Assert.Equal(panel.War.Militias.Select(militia => militia.Logo is not null), images.Select(image => image.Source is not null));
        window.Close();
    }

    [Fact]
    public void News_of_one_kind_leaves_the_others_alone()
    {
        var app = new TestApp(web: _web);
        PutStorms(app, ("plasma_a", FakeNewEden.Tama, 30));
        var panel = Open(app);
        var told = new List<string>();
        foreach (var kind in new ConflictPart[] { panel.Incursions, panel.Insurgencies, panel.Storms, panel.War })
        {
            kind.PropertyChanged += (_, _) => told.Add(kind.GetType().Name);
        }

        _web.Put("/incursions", """[{"constellation_id":20000020,"faction_id":500019,"has_boss":false,"infested_solar_systems":[30000142,30000144],"influence":0.5,"staging_solar_system_id":30000144,"state":"established","type":"Incursion"}]""");
        app.Time.Advance(400);
        Assert.Equal((0.5, false), (panel.Incursions.Items[0].Influence, panel.Incursions.Items[0].HasBoss));
        Assert.Equal([nameof(ConflictIncursions)], told.Distinct());
    }

    [Fact]
    public void Every_link_goes_somewhere_on_the_map()
    {
        var app = new TestApp(web: _web);
        var asked = new List<object>();
        app.Navigation.SystemRequested += system => asked.Add(system);
        app.Navigation.ConstellationRequested += constellation => asked.Add(constellation);
        app.Navigation.RegionRequested += region => asked.Add(region);
        var panel = Open(app);
        var incursion = panel.Incursions.Items[0];
        incursion.Show.Execute(null);
        incursion.ShowStaging.Execute(null);
        incursion.ShowRegion.Execute(null);
        panel.Insurgencies.Items[0].Show.Execute(null);
        panel.War.Militias[0].Show.Execute(null);
        var jita = app.Maps.Data[FakeNewEden.Jita];
        Assert.Equal([jita.Constellation, FakeNewEden.Perimeter, jita.Region, FakeNewEden.Tama, FakeNewEden.Tama], asked);
    }

    [Fact]
    public void Highlighting_uses_what_the_map_has_and_gives_back_what_it_showed()
    {
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Travel);
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Owner);
        var panel = Open(app);
        panel.IsHighlighted = true; // the overview has nothing to highlight
        Assert.Equal((false, BackgroundKind.Owner), (panel.IsHighlighted, map.Background.Value));

        panel.IsIncursions = true;
        panel.IsHighlighted = true;
        Assert.Equal((true, BackgroundKind.Incursions, ValueKind.Travel), (panel.IsHighlighted, map.Background.Value, map.Value!.Value));
        Assert.NotEmpty(map.Navigator.MapValues.Background);
        panel.IsHighlighted = false;
        Assert.Equal((false, BackgroundKind.Owner, ValueKind.Travel), (panel.IsHighlighted, map.Background.Value, map.Value!.Value));

        // Changes that the player makes on the map in the meantime are kept.
        panel.IsWar = true;
        panel.IsHighlighted = true;
        Assert.Equal(ValueKind.War, map.Value!.Value);
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.None);
        panel.IsHighlighted = false;
        Assert.Equal((ValueKind.Travel, BackgroundKind.None), (map.Value!.Value, map.Background.Value));
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.War);
        Assert.True(panel.IsHighlighted);
    }

    [AvaloniaFact]
    public void A_click_selects_a_double_click_shows_and_a_right_click_has_the_menu()
    {
        var app = new TestApp(web: _web);
        PutStorms(app, ("plasma_a", FakeNewEden.Tama, 30), ("electric_a", FakeNewEden.Jita, 1));
        var panel = Open(app);
        panel.IsStorms = true;
        SystemId? shown = null;
        app.Navigation.SystemRequested += system => shown = system;
        var view = new ConflictsView { DataContext = panel };
        var window = new Window { Width = 360, Height = 500, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var list = view.FindControl<ConflictList>("StormsList")!.FindControl<ListBox>("List")!;

        Click(0, MouseButton.Left);
        Assert.Equal((FakeNewEden.Tama, null, 0), (app.Navigation.Selected, shown, list.SelectedIndex));
        var effect = view.FindControl<TextBlock>("EffectText")!;
        Assert.Equal((true, Strings.StormPlasma), (effect.IsEffectivelyVisible, effect.Text));

        // The selected system is shared by all panels.
        app.Navigation.Select(FakeNewEden.Jita);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((1, Strings.StormElectric), (list.SelectedIndex, effect.Text));
        app.Navigation.Select(FakeNewEden.Claimed);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((-1, false), (list.SelectedIndex, effect.IsEffectivelyVisible));

        // Changing the order or filter does not select anything.
        panel.Storms.Order = panel.Storms.Orders.Single(choice => choice.Value == StormOrder.Newest);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(FakeNewEden.Claimed, app.Navigation.Selected);

        Click(0, MouseButton.Right);
        Assert.Equal((FakeNewEden.Jita, null, true), (app.Navigation.Selected, shown, list.ContextFlyout!.IsOpen));
        list.ContextFlyout.Hide();
        Click(1, MouseButton.Left);
        Click(1, MouseButton.Left);
        Assert.Equal((FakeNewEden.Tama, FakeNewEden.Tama), (app.Navigation.Selected, shown));
        window.Close();

        void Click(int row, MouseButton button)
        {
            var container = list.ContainerFromIndex(row)!;
            var at = container.TranslatePoint(new(container.Bounds.Width * 0.6, 6), window)!.Value;
            window.MouseDown(at, button);
            window.MouseUp(at, button);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Tabs_become_a_list_where_there_is_no_room_and_only_rows_in_view_are_made()
    {
        var app = new TestApp(web: _web);
        PutWar(app, 150);
        var panel = Open(app);
        var view = new ConflictsView { DataContext = panel };
        var window = new Window { Width = 260, Height = 500, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((false, true, 1), (view.FindControl<Control>("Tabs")!.IsVisible, view.FindControl<Control>("TabChoice")!.IsVisible, view.TileColumns));
        view.FindControl<ComboBox>("TabBox")!.SelectedIndex = 4;
        Dispatcher.UIThread.RunJobs();
        Assert.True(panel.IsWar && view.FindControl<Control>("WarPage")!.IsVisible);
        Assert.InRange(view.FindControl<ConflictList>("ContestedList")!.GetVisualDescendants().OfType<ListBoxItem>().Count(), 1, 40);

        window.Width = 900;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((true, false, 4), (view.FindControl<Control>("Tabs")!.IsVisible, view.FindControl<Control>("TabChoice")!.IsVisible, view.TileColumns));
        view.FindControl<RadioButton>("OverviewTab")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((ConflictTab.Overview, true), (panel.Tab, view.FindControl<Control>("OverviewPage")!.IsVisible));
        Assert.InRange(view.FindControl<ConflictList>("NearbyList")!.GetVisualDescendants().OfType<ListBoxItem>().Count(), 1, 40);
        window.Close();
    }

    public static TheoryData<ConflictTab, string, double> Sizes => new MatrixTheoryData<ConflictTab, string, double>(Enum.GetValues<ConflictTab>(), ["en", "de", "ru"], [1, 1.5]);

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public void Everything_fits_at_every_width(ConflictTab tab, string language, double textSize)
    {
        using var session = new LiveSession(_web);
        var app = session.App;
        PutStorms(app, ("plasma_a", FakeNewEden.Tama, 30), ("electric_a", FakeNewEden.Jita, 1));
        PutWar(app, 40);
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo(language);
        Application.Current!.Resources["ControlContentThemeFontSize"] = 14 * textSize;
        Application.Current.Resources["SmallFontSize"] = 12 * textSize;
        try
        {
            using var panel = new ConflictsViewModel("conflicts", app.Live, app.World, app.Maps, app.Navigation, app.Settings, app.Panel<MapViewModel>("map").Actions) { Tab = tab };
            panel.Appear(true);
            app.Time.Advance(4);
            app.Navigation.Select(FakeNewEden.Jita);
            Assert.True(panel is { Incursions.Items.Count: 1, Insurgencies.Items.Count: 1, Storms.Items.Count: 2, Nearby.HasPlace: true } && panel.War.Contested.Count > 10);
            var window = new Window { Width = 240, Height = 500, Content = new ConflictsView { DataContext = panel }, FontSize = 14 * textSize };
            window.Show();
            foreach (int width in new[] { 240, 320, 420, 600, 1000 })
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                var controls = window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible).ToList();
                Assert.All(controls.OfType<ScrollViewer>(), scroll => Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, $"scrolls sideways at {width}"));
                Assert.All(controls.Where(control => control is Button or ComboBox or ProgressBar or TextBlock && control.Bounds.Width > 0), control =>
                {
                    double right = control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X;
                    Assert.True(right <= width + 1, $"{control} {control.Name} {(control as TextBlock)?.Text} ends at {right} of {width}");
                });
                Assert.All(controls.OfType<TextBlock>().Where(text => text.Text is "Jita" or "Tama"), name => Assert.True(name.Bounds.Width >= 20 * textSize, $"the name of the system is cut off at {width}"));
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

    private static ConflictsViewModel Open(TestApp app)
    {
        var panel = app.Panel<ConflictsViewModel>("conflicts");
        panel.Appear(true);
        app.Time.Advance(3);
        return panel;
    }

    private void PutStorms(TestApp app, params (string Kind, SystemId System, double Hours)[] storms) =>
        _web.Put("/v2/public/observations", $"[{string.Join(',', storms.Select(storm => FormattableString.Invariant(
            $$"""{"created_at":"{{app.Time.GetUtcNow().AddHours(-storm.Hours):yyyy-MM-ddTHH:mm:ssZ}}","observation_type":"{{storm.Kind}}","observation_category":"storm","system_id":{{storm.System.Value}}}""")))}]");

    /// <summary>Half of the systems for each of two enemies, each with a different number of points. The first has the maximum, the last none.</summary>
    /// <param name="changed">A system that gets a few more points than usual.</param>
    private void PutWar(TestApp app, int count, int changed = -1)
    {
        var systems = app.Maps.Data.Systems.OrderBy(system => system.Id == FakeNewEden.Tama ? 0 : 1).ThenBy(system => system.Id.Value).Take(count).ToList();
        _web.Put("/fw/systems", $"[{string.Join(',', systems.Select((system, i) =>
            $$"""{"solar_system_id":{{system.Id.Value}},"owner_faction_id":500004,"occupier_faction_id":{{(i % 2 == 0 ? 500001 : 500004)}},"contested":"{{(i == 0 ? "vulnerable" : i == count - 1 ? "uncontested" : "contested")}}","victory_points":{{(i == 0 ? 3000 : i == count - 1 ? 0 : 3000 - (i * 15) + (i == changed ? 5 : 0))}},"victory_points_threshold":3000}"""))}]");
    }
}
