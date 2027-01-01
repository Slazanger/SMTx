using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Characters;
using SMTx.App.Docking;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Options;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Overlay;
using SMTx.App.Workspaces;
using WindowEdge = SMTx.App.Panels.WindowEdge;

namespace SMTx.App.Tests;

public sealed class MainWindowTests : IDisposable
{
    private readonly TestUi _ui = new();
    private readonly SettingsService _settings = new(null, TimeProvider.System);
    private readonly FakeOverlayPlatform _overlays = new();
    private readonly RealWindows _windows;

    public MainWindowTests() => _windows = new RealWindows(_overlays);

    public void Dispose() => _ui.Dispose();

    [AvaloniaFact]
    public async Task Window_shows_the_real_map_once_it_is_loaded()
    {
        var (window, main) = Open();
        Assert.Equal("SMTx 1.2.3", window.Title);
        Assert.Equal(Strings.Loading, window.FindControl<TextBlock>("MessageText")?.Text);

        await LoadAsync(main);

        var map = window.FindDescendantOfType<MapView>();
        Assert.True(((MapViewModel?)map?.DataContext)?.Navigator.View.Width > 0);
        Assert.Equal(["camps", "details", "kills", "map", "regions"], Layout(window).OpenPanels.Order());
        window.Close();
    }

    [AvaloniaFact]
    public async Task Broken_map_data_is_reported()
    {
        var main = _ui.Start(run => new MainWindowViewModel("1.2.3", _settings, new FakeServices(), Platform.Nothing, run));

        await main.LoadAsync(() => throw new InvalidDataException("bad file"), TestContext.Current.CancellationToken);

        Assert.Null(main.Shell);
        Assert.Contains("bad file", main.Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Panels_open_are_remembered_and_can_be_reset()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var shell = main.Shell!;
        shell.Navigation.ShowPanel("route");
        shell.NewMapCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["camps", "details", "kills", "map", "map-2", "regions", "route"], Layout(window).OpenPanels.Order());
        window.Close();

        var (again, second) = Open();
        await LoadAsync(second);
        Assert.Equal(["camps", "details", "kills", "map", "map-2", "regions", "route"], Layout(again).OpenPanels.Order());

        second.Shell!.ResetLayoutCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["camps", "details", "kills", "map", "regions"], Layout(again).OpenPanels.Order());
        again.Close();
    }

    [AvaloniaFact]
    public async Task Another_workspace_moves_the_panels_and_the_own_one_comes_back()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var shell = main.Shell!;
        shell.NewMapCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        ((MapViewModel)shell.Panels.Find("map-2")!.Content).Activate();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "WorkspaceBox");
        Assert.Equal(WorkspaceIds.Custom, ((WorkspaceChoice)box.SelectedItem!).Id);

        box.SelectedItem = shell.Workspaces.Choices.Single(choice => choice.Id == WorkspaceIds.Strategic);
        Dispatcher.UIThread.RunJobs();
        string[] preset = ["bookmarks", "conflicts", "details", "map", "regions", "sovereignty"];
        Assert.Equal(preset, Layout(window).OpenPanels.Order());
        Assert.True(((MapViewModel)shell.Panels.Find("map")!.Content).IsActive);

        // Bringing another tab to the front does not count as a change.
        shell.Navigation.ShowPanel("conflicts");
        Layout(window).Save();
        box.SelectedItem = shell.Workspaces.Choices.Single(choice => choice.Id == WorkspaceIds.Custom);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["camps", "details", "kills", "map", "map-2", "regions"], Layout(window).OpenPanels.Order());

        // Opening another panel does, even if the player switches to another workspace straight away.
        box.SelectedItem = shell.Workspaces.Choices.Single(choice => choice.Id == WorkspaceIds.Strategic);
        Dispatcher.UIThread.RunJobs();
        shell.Navigation.ShowPanel("route");
        box.SelectedItem = shell.Workspaces.Choices.Single(choice => choice.Id == WorkspaceIds.Hunt);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(WorkspaceIds.Hunt, _settings.Current.Workspace);
        shell.Navigation.ShowPanel("jumps");
        Layout(window).Save();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(WorkspaceIds.Custom, ((WorkspaceChoice)box.SelectedItem!).Id);
        Assert.Contains("jumps", Layout(window).OpenPanels);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Panels_that_are_moved_in_the_picture_move_on_the_screen()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var shell = main.Shell!;
        _settings.Change(s => s with { Workspaces = [WorkspaceTests.Simple] });
        shell.Workspaces.Current = shell.Workspaces.Choices.Single(choice => choice.Id == WorkspaceIds.Travel);
        shell.Navigation.ShowOptions("workspaces");
        Dispatcher.UIThread.RunJobs();
        var page = window.OwnedWindows.OfType<OptionsWindow>().Single().GetVisualDescendants().OfType<WorkspaceOptionsView>().Single();
        var picture = page.FindControl<LayoutPicture>("Picture")!;
        Assert.Equal(["map", "regions", "route", "connections", "jumps", "details"], Chips().Select(chip => (string?)chip.Tag));
        Assert.DoesNotContain(MoveHere(), button => button.IsVisible);

        Press(Chips().Single(chip => (string?)chip.Tag == "connections"));
        Assert.Equal("connections", Chips().Single(chip => chip.IsChecked == true).Tag);
        Assert.Equal([true, false, true], MoveHere().Select(button => button.IsVisible));
        page.FindControl<WrapPanel>("PlaceActions")!.Children.OfType<Button>().Single(button => button.CommandParameter is WindowEdge.Bottom).Command!.Execute(WindowEdge.Bottom);
        Dispatcher.UIThread.RunJobs();
        Press(MoveHere()[^1]);
        Press(Chips().Single(chip => (string?)chip.Tag == "details"));
        page.FindControl<WrapPanel>("PlaceActions")!.Children.OfType<Button>().Single(button => button.CommandParameter is WindowEdge.Right).Command!.Execute(WindowEdge.Right);
        Dispatcher.UIThread.RunJobs();

        Layout(window).Save();
        Assert.Equal("Row(Tabs(map,regions),Column(Tabs(route),Row(Tabs(jumps,connections),Tabs(details))))", _settings.Current.Layout!.Arrangement);
        Assert.Equal(WorkspaceIds.Travel, _settings.Current.Workspace);

        // Panels are dragged below the whole right side, beside another tab, and next to the maps.
        Drag("route", Area(Chip("details")).BottomRight + new Point(-20, -12));
        Assert.Equal("Row(Tabs(map,regions),Column(Row(Tabs(jumps,connections),Tabs(details)),Tabs(route)))", Arrangement());
        var beside = RectOf(Chip("connections"));
        Drag("route", beside.TopLeft + new Point(6, beside.Height / 2));
        Assert.Equal("Row(Tabs(map,regions),Tabs(jumps,route,connections),Tabs(details))", Arrangement());
        Drag("regions", Area(Chip("map")).Center + new Point(0, 150));
        Assert.Equal("Row(Column(Tabs(map),Tabs(regions)),Tabs(jumps,route,connections),Tabs(details))", Arrangement());

        // Maps cannot become tabs beside other panels, and dropping a panel outside changes nothing.
        Drag("map", Area(Chip("details")).Center);
        Assert.Equal(2, _settings.Current.Layout.Groups.Count(group => group.IsMain));
        string last = Arrangement();
        Drag("details", new Point(-30, 20));
        Assert.Equal(last, Arrangement());
        Assert.DoesNotContain(Chips(), chip => chip.IsChecked == true && (string?)chip.Tag != "details");

        // The divider beside the maps is dragged to the left.
        var line = picture.GetVisualDescendants().OfType<GridSplitter>().First(line => line.ResizeDirection == GridResizeDirection.Columns);
        line.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        var options = (Window)TopLevel.GetTopLevel(line)!;
        var from = line.TranslatePoint(new Point(3, line.Bounds.Height / 2), options)!.Value;
        double before = _settings.Current.Layout.Main.Areas![1].Share;
        options.MouseDown(from, MouseButton.Left);
        options.MouseMove(from - new Point(60, 0));
        options.MouseUp(from - new Point(60, 0), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Layout(window).Save();
        Assert.InRange(_settings.Current.Layout.Main.Areas![1].Share, before + 0.05, before + 0.3);
        Assert.Equal(WorkspaceIds.Travel, _settings.Current.Workspace);
        window.Close();

        ToggleButton Chip(string id) => Chips().Single(chip => (string?)chip.Tag == id);
        Rect RectOf(Visual control) => new(control.TranslatePoint(default, picture)!.Value, control.Bounds.Size);
        Rect Area(Visual chip) => RectOf(chip.FindAncestorOfType<ScrollViewer>()!);
        string Arrangement()
        {
            Layout(window).Save();
            return _settings.Current.Layout!.Arrangement;
        }

        void Drag(string id, Point to)
        {
            picture.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            var root = (Window)TopLevel.GetTopLevel(picture)!;
            var (from, target) = (picture.TranslatePoint(RectOf(Chip(id)).Center, root)!.Value, picture.TranslatePoint(to, root)!.Value);
            root.MouseDown(from, MouseButton.Left);
            root.MouseMove(from + new Point(8, 0));
            root.MouseMove(target);
            root.MouseUp(target, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        List<ToggleButton> Chips() => [.. picture.GetVisualDescendants().OfType<ToggleButton>()];
        List<Button> MoveHere() => [.. picture.GetVisualDescendants().OfType<Button>().Where(button => button.GetType() == typeof(Button))];
        static void Press(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public async Task The_options_edit_the_workspace_that_is_on_the_screen()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var shell = main.Shell!;
        shell.Workspaces.Current = shell.Workspaces.Choices.Single(choice => choice.Id == WorkspaceIds.Travel);
        shell.Navigation.ShowOptions("workspaces");
        Dispatcher.UIThread.RunJobs();
        var options = window.OwnedWindows.OfType<OptionsWindow>().Single();
        var page = options.GetVisualDescendants().OfType<WorkspaceOptionsView>().Single();
        var model = (WorkspaceOptionsViewModel)page.DataContext!;
        var edit = page.FindControl<ComboBox>("EditBox")!;
        Assert.Equal(WorkspaceIds.Travel, ((WorkspaceChoice)edit.SelectedItem!).Id);

        var ticks = page.FindControl<ItemsControl>("PanelList")!.GetVisualDescendants().OfType<CheckBox>().ToList();
        Assert.True(ticks.Single(tick => ((WorkspacePart)tick.DataContext!).Id == "route").IsChecked);
        ticks.Single(tick => ((WorkspacePart)tick.DataContext!).Id == "fleet").IsChecked = true;
        ticks.Single(tick => ((WorkspacePart)tick.DataContext!).Id == "route").IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Layout(window).Save();
        Assert.Equal(["bookmarks", "camps", "conflicts", "connections", "details", "fleet", "jumps", "kills", "map", "regions", "signatures"], Layout(window).OpenPanels.Order());
        Assert.Equal(WorkspaceIds.Travel, _settings.Current.Workspace);

        // A name that has just been typed is saved, even if the window is closed straight away.
        model.CopyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "WorkspaceBox");
        Assert.True(model.IsOwn);
        Assert.Equal(model.Selected, box.SelectedItem);
        Assert.Equal(model.Selected.Id, _settings.Current.Workspace);
        Assert.Equal(model.Selected, edit.SelectedItem);
        var name = page.FindControl<TextBox>("NameBox")!;
        Assert.Equal(Strings.WorkspaceNewName, name.Text);
        name.Focus();
        name.Text = "Roams";
        options.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Roams", ((WorkspaceChoice)box.SelectedItem!).Name);
        window.Close();
    }

    [AvaloniaFact]
    public async Task A_layout_with_panels_that_do_not_exist_still_opens_and_a_missing_map_comes_back()
    {
        _settings.Change(s => s with
        {
            Layout = new SavedLayout(
                new SavedArea(AreaKind.Column, Areas:
                [
                    new SavedArea(AreaKind.Tabs, 0.5, Panels: ["details", "details", "future"]),
                    new SavedArea(AreaKind.Tabs, double.NaN, Panels: ["alerts", "gone"]),
                ]),
                [],
                [new SavedFold("route", WindowEdge.Bottom), new SavedFold("details", WindowEdge.Left)]),
        });
        var (window, main) = Open();
        await LoadAsync(main);
        Assert.Equal(["details", "route"], Layout(window).OpenPanels.Order());
        Layout(window).Save();
        Assert.Equal([new SavedFold("route", WindowEdge.Bottom)], _settings.Current.Layout!.Folded!);

        main.Shell!.Navigation.ShowSystem(TestApp.Jita);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("map", Layout(window).OpenPanels);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Another_language_changes_every_text_at_once_and_keeps_the_rest()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var before = main.Shell!;
        before.Navigation.ShowSystem(TestApp.Jita);

        _settings.Change(s => s with { Language = "zh-Hans" });
        await WaitAsync(() => main.Shell != before);
        Dispatcher.UIThread.RunJobs();

        // Checks what is on screen, not only the model behind it.
        Assert.Contains("查找", window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        Assert.DoesNotContain("Find", window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        Assert.Contains("显示整个新伊甸", window.GetVisualDescendants().OfType<Button>().Select(button => ToolTip.GetTip(button)));
        main.Shell!.NewMapCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("map-2", Layout(window).OpenPanels);

        Assert.Equal("地图", main.Shell!.Panels.Find("map")?.Name);
        Assert.Equal("吉他", ((SMTx.App.Details.DetailsViewModel)main.Shell.Panels.Find("details")!.Content).Name);
        var picked = ((MapViewModel)main.Shell.Panels.Find("map")!.Content).Navigator;
        Assert.Equal((TestApp.Jita, SMTx.Core.Maps.NameLanguage.Chinese), (picked.Selected!.Value, picked.Geometry.Text.Language));
        window.Close();
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
    }

    [AvaloniaFact]
    public async Task A_floating_window_comes_back_named_and_where_it_can_be_reached()
    {
        _settings.Change(s => s with
        {
            Layout = new SavedLayout(
                new SavedArea(AreaKind.Row, Areas: [new SavedArea(AreaKind.Tabs, 0.3, Panels: ["details"]), new SavedArea(AreaKind.Tabs, 0.7, Panels: ["map"], IsMain: true)]),
                [new SavedPanelWindow(50000, 50000, 500, 400, new SavedArea(AreaKind.Tabs, 1, Panels: ["map-2"], IsMain: true))]),
        });
        var opened = new List<Window>();
        using var watching = Window.WindowOpenedEvent.AddClassHandler(typeof(Window), (sender, _) => opened.Add((Window)sender!));
        var (window, main) = Open();
        await LoadAsync(main);

        // It changes theme along with the main window, and stays the same window.
        var app = (SmtxApplication)Avalonia.Application.Current!;
        var floating = Assert.Single(opened, other => other != window);
        app.ApplyLook(new AppSettings { Appearance = new("light-grey") });
        Dispatcher.UIThread.RunJobs();
        var toolbar = floating.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("toolbar"));
        Assert.Equal(Avalonia.Media.Colors.White, ((Avalonia.Media.ISolidColorBrush)toolbar.Background!).Color);
        Assert.Equal([floating], opened.Where(other => other != window));
        app.ApplyLook(new AppSettings());

        Layout(window).Save();
        var saved = Assert.Single(_settings.Current.Layout!.Windows!);
        Assert.InRange(saved.X, 0, 5000);
        Assert.Equal(["map-2"], saved.Area.Panels!);
        window.Close();
    }

    [Fact]
    public void A_window_stays_where_it_is_while_its_title_bar_is_on_a_screen()
    {
        PixelRect[] screens = [new(0, 0, 1920, 1080), new(-1920, 0, 1920, 1080)];
        var area = new SavedArea(AreaKind.Tabs, 1, Panels: ["map"]);

        Assert.Equal(-1500, DockingLayout.Reachable(new(-1500, 20, 500, 400, area), screens).X);
        Assert.Equal(60, DockingLayout.Reachable(new(-1500, 20, 500, 400, area), screens[..1]).X);
        Assert.Equal(60, DockingLayout.Reachable(new(100, -500, 500, 400, area), screens).Y);
    }

    [AvaloniaFact]
    public async Task The_find_box_works_with_the_keyboard_alone()
    {
        var (window, main) = Open();
        await LoadAsync(main);

        window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.Control);
        Assert.True(main.Shell!.Find.IsOpen);
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<TextBox>(window.FocusManager?.GetFocusedElement());
        window.KeyTextInput("jita");
        Assert.Equal("jita", main.Shell.Find.Text);
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(TestApp.Jita, main.Shell.Navigation.Selected);
        Assert.False(main.Shell.Find.IsOpen);

        window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.Control);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(main.Shell.Find.IsOpen);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Full_screen_goes_back_to_how_the_window_was()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        window.WindowState = WindowState.Maximized;

        window.KeyPressQwerty(PhysicalKey.F11, RawInputModifiers.None);
        Assert.Equal(WindowState.FullScreen, window.WindowState);
        window.KeyPressQwerty(PhysicalKey.F11, RawInputModifiers.None);

        Assert.Equal(WindowState.Maximized, window.WindowState);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Right_click_on_a_system_selects_it_and_opens_the_menu_but_not_on_empty_space()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var control = window.FindDescendantOfType<MapControl>()!;
        var navigator = control.Navigator!;
        navigator.ShowSystem(TestApp.Jita);
        navigator.Advance(TimeSpan.Zero);
        navigator.Advance(TimeSpan.FromSeconds(5));
        navigator.Select(null);

        Click(new Avalonia.Point(3, 3));
        Assert.False(control.ContextFlyout!.IsOpen);
        Click(new Avalonia.Point(control.Bounds.Width / 2, control.Bounds.Height / 2));

        Assert.Equal(TestApp.Jita, navigator.Selected);
        Assert.True(control.ContextFlyout.IsOpen);
        window.Close();

        void Click(Avalonia.Point at)
        {
            var place = control.TranslatePoint(at, window)!.Value;
            window.MouseDown(place, MouseButton.Right);
            window.MouseUp(place, MouseButton.Right);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public async Task Double_click_on_a_system_beyond_the_region_opens_its_region()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var control = window.FindDescendantOfType<MapControl>()!;
        var model = (MapViewModel)main.Shell!.Panels.Find("map")!.Content;
        var box = control.FindAncestorOfType<MapView>()!.FindControl<ComboBox>("RegionBox")!;
        box.SelectedItem = model.RegionChoices.Single(choice => choice.Name == "Delve");
        Dispatcher.UIThread.RunJobs();
        var (scene, navigator) = (model.Navigator.Scene, model.Navigator);
        int index = Enumerable.Range(0, scene.Systems.Length).First(scene.IsOutside);
        var at = navigator.Camera.ToView(navigator.Geometry.Layout.Points[index], navigator.View);
        var place = control.TranslatePoint(new Avalonia.Point(at.X, at.Y), window)!.Value;

        for (int i = 0; i < 2; i++)
        {
            window.MouseDown(place, MouseButton.Left);
            window.MouseUp(place, MouseButton.Left);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Equal((scene.Systems[index].Region, scene.Systems[index].Id), (navigator.Scene.Region, navigator.Selected));
        Assert.Equal(model.OnlyRegion, box.SelectedItem);
        window.Close();
    }

    [AvaloniaFact]
    public async Task The_tab_of_a_map_says_which_region_it_shows()
    {
        _settings.Change(s => s with
        {
            Layout = new SavedLayout(
                new SavedArea(AreaKind.Tabs, 1, Panels: ["map"], IsMain: true),
                [new SavedPanelWindow(50, 50, 500, 400, new SavedArea(AreaKind.Tabs, 1, Panels: ["map-2"], IsMain: true))]),
        });
        var (window, main) = Open();
        await LoadAsync(main);
        var other = Assert.Single(Layout(window).PanelWindows);
        Assert.Contains("New Eden", Tabs(window));
        Assert.Equal("New Eden - SMTx", other.Title);

        Show("map", "Delve");
        Show("map-2", "Domain");
        Assert.Contains("Delve", Tabs(window));
        Assert.DoesNotContain("New Eden", Tabs(window));
        Assert.Contains("Domain", Tabs(other));
        Assert.Equal("Domain - SMTx", other.Title);

        main.Shell!.NewMapCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Delve", "New Eden"], Tabs(window).Order());

        Show("map", Strings.WholeMap);
        Assert.Equal(["New Eden", "New Eden"], Tabs(window));
        window.Close();

        void Show(string id, string region)
        {
            var map = (MapViewModel)main.Shell!.Panels.Find(id)!.Content;
            map.OnlyRegion = map.RegionChoices.Single(choice => choice.Name == region);
            Dispatcher.UIThread.RunJobs();
        }

        static List<string?> Tabs(Window window) =>
            [.. window.GetVisualDescendants().OfType<Dock.Avalonia.Controls.DocumentTabStripItem>().Select(tab => tab.GetVisualDescendants().OfType<TextBlock>().First().Text)];
    }

    [AvaloniaFact]
    public async Task Every_panel_has_a_view()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        foreach (var info in main.Shell!.Panels.Available)
        {
            var place = new Window { Width = 400, Height = 600, Content = main.Shell.Panels.Find(info.Id)!.Content };
            place.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(place.GetVisualDescendants().OfType<UserControl>().Any(), $"{info.Id} shows only the name of its class");
            place.Close();
        }

        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("ru")]
    public async Task Every_tab_of_the_options_opens_and_fits_even_with_large_text(string language)
    {
        var (window, main) = Open(language);
        await LoadAsync(main);
        Avalonia.Application.Current!.Resources["ControlContentThemeFontSize"] = 14.0 * 1.5;
        foreach (var tab in main.Shell!.Options.Tabs)
        {
            main.Shell.Navigation.ShowOptions(tab.Id);
            var options = Assert.Single(window.OwnedWindows.OfType<OptionsWindow>());
            options.Width = options.MinWidth;
            Dispatcher.UIThread.RunJobs();
            var page = options.FindDescendantOfType<OptionsView>()!.GetVisualDescendants().OfType<UserControl>().Single(view => view.DataContext == main.Shell.Options.Page);
            Assert.True(main.Shell.Options.Page.IsShown);
            Assert.All(page.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible), button =>
                Assert.True(button.TranslatePoint(new(button.Bounds.Width, 0), options)!.Value.X <= options.MinWidth + 1, $"{button.Content} of {tab.Id} does not fit"));
        }

        window.Close();
        Avalonia.Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
    }

    [AvaloniaFact]
    public async Task Options_open_from_a_panel_stay_open_in_another_language_and_close_with_the_app()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var before = main.Shell!;
        ((SMTx.App.World.KillsViewModel)before.Panels.Find("kills")!.Content).OpenOptionsCommand.Execute(null);
        var options = Assert.Single(window.OwnedWindows.OfType<OptionsWindow>());
        Assert.Equal(("kills", "Options - SMTx"), (before.Options.Selected.Id, options.Title));

        _settings.Change(s => s with { Language = "de" });
        await WaitAsync(() => main.Shell != before);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(options, Assert.Single(window.OwnedWindows.OfType<OptionsWindow>()));
        Assert.Equal(("kills", "Optionen - SMTx"), (main.Shell!.Options.Selected.Id, options.Title));
        Assert.Contains("Allgemein", options.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));

        // Once closed, the options do not come back after the next change of language.
        options.Close();
        Assert.False(main.Shell.Options.IsOpen);
        main.Shell.OpenOptionsCommand.Execute(null);
        var again = Assert.Single(window.OwnedWindows.OfType<OptionsWindow>());
        Assert.Equal("kills", main.Shell.Options.Selected.Id);

        bool closed = false;
        again.Closed += (_, _) => closed = true;
        window.Close();
        Assert.True(closed);
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
    }

    [AvaloniaFact]
    public async Task The_characters_have_a_window_that_stays_in_another_language_and_closes_with_the_app()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        var before = main.Shell!;
        before.OpenCharactersCommand.Execute(null);
        before.OpenOptionsCommand.Execute(null);
        var characters = Assert.Single(window.OwnedWindows.OfType<CharacterWindow>());
        Assert.Equal("Characters - SMTx", characters.Title);

        _settings.Change(s => s with { Language = "de" });
        await WaitAsync(() => main.Shell != before);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(characters, Assert.Single(window.OwnedWindows.OfType<CharacterWindow>()));
        Assert.Equal(("Charaktere - SMTx", 2), (characters.Title, window.OwnedWindows.Count));

        characters.Close();
        Assert.Equal((false, true), (main.Shell!.Characters.IsOpen, main.Shell.Options.IsOpen));
        main.Shell.OpenCharactersCommand.Execute(null);
        bool closed = false;
        Assert.Single(window.OwnedWindows.OfType<CharacterWindow>()).Closed += (_, _) => closed = true;
        window.Close();
        Assert.True(closed);
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
    }

    // German and Russian have the longest texts.
    public static TheoryData<string, string> SmallPanels => new MatrixTheoryData<string, string>(["details", "kills", "camps", "signatures", "hubs", "fleet", "map", "route", "connections", "jumps", "overlay"], ["en", "de", "ru"]);

    [AvaloniaTheory]
    [MemberData(nameof(SmallPanels))]
    public async Task Panels_for_small_screens_fit_the_width_of_a_phone_even_with_large_text(string id, string language)
    {
        var (window, main) = Open(language);
        await LoadAsync(main);
        Avalonia.Application.Current!.Resources["ControlContentThemeFontSize"] = 14.0 * 1.5;
        main.Shell!.Navigation.Select(TestApp.Jita);
        var actions = ((SMTx.App.Details.DetailsViewModel)main.Shell.Panels.Find("details")!.Content).Actions;
        actions.StartRouteCommand.Execute(null);
        actions.AvoidConstellationCommand.Execute(null);
        actions.ToggleReachCommand.Execute(null);
        actions.JumpFromHereCommand.Execute(null);
        main.Shell.Navigation.Select(new(30002813)); // Tama
        actions.AddWaypointCommand.Execute(null);
        actions.JumpToHereCommand.Execute(null);
        actions.StartRouteCommand.Execute(null);
        actions.AddWaypointCommand.Execute(null);
        var panel = main.Shell.Panels.Find(id)!;
        if (panel.Content is SMTx.App.Travel.ConnectionsViewModel connections)
        {
            connections.Pasted = "Tama --> Old Man Star";
            connections.ImportCommand.Execute(null);
        }

        if (panel.Content is SMTx.App.Travel.JumpsViewModel jumps)
        {
            jumps.To.Text = "1DQ1-A";
            jumps.To.Take();
            jumps.Steps[2].IsOpen = true;
            jumps.Steps[2].Others[0].Use.Execute(null);
            Assert.True(jumps.Steps[2] is { IsPicked: true, IsOpen: true });
            jumps.Next.Text = "HED-GP";
            jumps.Next.Take();
            jumps.From.Text = "an";
            jumps.ShowsOptions = true;
        }

        Assert.Equal(id != "overlay", panel.Info.SuitsSmallScreen); // phones have no overlays, but the panel can be just as narrow in a dock
        var phone = new Window { Width = 360, Height = 640, Content = panel.Content };
        phone.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.All(phone.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible), button =>
            Assert.True(button.TranslatePoint(new(button.Bounds.Width, 0), phone)!.Value.X <= 361, $"{button.Content} does not fit"));
        phone.Close();
        window.Close();
        Avalonia.Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
    }

    [AvaloniaFact]
    public async Task An_overlay_is_a_window_that_closes_with_the_main_one_and_opens_again_with_it()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        main.Shell!.ToggleOverlayCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var overlay = Assert.Single(_windows.Open);
        Assert.Equal((true, false, WindowDecorations.None), (overlay.Topmost, overlay.ShowInTaskbar, overlay.WindowDecorations));
        Assert.Equal(Strings.OverlayWaits, overlay.FindControl<TextBlock>("MessageText")!.Text);
        Assert.True(overlay.FindControl<StackPanel>("Buttons")!.IsVisible);

        // Changing the language recreates it with the translated texts.
        _settings.Change(s => s with { Language = "de" });
        await WaitAsync(() => _windows.Open.SingleOrDefault() is { } now && now != overlay);
        Assert.Equal("Jäger", _windows.Open[0].FindControl<Button>("ModeButton")!.Content);

        _overlays.Press();
        Dispatcher.UIThread.RunJobs();
        Assert.False(_windows.Open[0].FindControl<StackPanel>("Buttons")!.IsVisible);
        Assert.False(_windows.Open[0].FindControl<Border>("Grip")!.IsVisible);
        Assert.True(_windows.Open[0].FindControl<TextBlock>("HintText")!.IsVisible);

        window.Close();
        Assert.Empty(_windows.Open);
        Assert.False(_overlays.IsHeld);

        var (again, second) = Open();
        await LoadAsync(second);
        var button = Assert.Single(_windows.Open).FindControl<Button>("CloseButton")!;
        button.Command!.Execute(null);
        Assert.Empty(_windows.Open);
        Assert.False(second.Shell!.IsOverlayOpen);
        again.Close();
    }

    [AvaloniaFact]
    public async Task Region_names_grow_with_the_text_size()
    {
        var (window, main) = Open();
        await LoadAsync(main);
        main.Shell!.Navigation.ShowPanel("regions");
        Dispatcher.UIThread.RunJobs();
        var picture = window.FindDescendantOfType<SMTx.App.Regions.RegionsView>()!.FindControl<Viewbox>("Picture")!;
        double normal = picture.Width;

        Avalonia.Application.Current!.Resources["ControlContentThemeFontSize"] = 14.0 * 2;
        Dispatcher.UIThread.RunJobs();

        Assert.True(picture.Width >= normal * 1.5, $"{normal} became {picture.Width}");
        Avalonia.Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
        window.Close();
    }

    [Fact]
    public void Version_leaves_out_the_commit()
    {
        string version = MainWindowViewModel.ReadVersion();

        Assert.NotEmpty(version);
        Assert.DoesNotContain('+', version);
    }

    private static DockingLayout Layout(Window window) => window.FindDescendantOfType<DockingLayout>()!;

    private static async Task LoadAsync(MainWindowViewModel main)
    {
        await main.LoadAsync(ShippedMapData.Load, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitAsync(Func<bool> done)
    {
        for (int i = 0; i < 500 && !done(); i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(done());
    }

    [AvaloniaTheory]
    [InlineData("LegendButton", 1900)]
    [InlineData("OwnButton", 1900)]
    [InlineData("ToolsButton", 700)]
    public async Task The_buttons_of_the_map_open_with_a_click(string name, double width)
    {
        var (window, main) = Open();
        window.Width = width;
        await main.LoadAsync(ShippedMapData.Load, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        var button = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);
        var place = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;

        window.MouseDown(place, MouseButton.Left);
        window.MouseUp(place, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.True(button.Flyout!.IsOpen);
        Assert.True(((Control)((Flyout)button.Flyout).Content!).Bounds.Height > 50);
        window.Close();
    }

    private (MainWindow Window, MainWindowViewModel Main) Open(string language = "en")
    {
        _settings.Change(s => s with { Language = language });
        var main = _ui.Start(run => new MainWindowViewModel("1.2.3", _settings, new FakeServices(), new Platform(Overlays: _overlays), run, overlayHost: _windows));
        var window = new MainWindow(main, _settings);
        window.Show();
        return (window, main);
    }

    /// <summary>The app's real overlay windows, for looking at them.</summary>
    private sealed class RealWindows(IOverlayPlatform platform) : IOverlayHost
    {
        private readonly OverlayWindows _host = new(platform);

        public List<OverlayWindow> Open { get; } = [];

        IOverlayWindow IOverlayHost.Open(OverlayViewModel model)
        {
            var window = (OverlayWindow)_host.Open(model);
            Open.Add(window);
            window.Closed += (_, _) => Open.Remove(window);
            return window;
        }
    }
}
