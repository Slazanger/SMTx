using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Companion;
using SMTx.App.Docking;
using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.Core.Alerts;

namespace SMTx.App.Tests;

/// <summary>The fixed layouts of phones, tablets and browsers.</summary>
public sealed class CompanionTests : IDisposable
{
    private static readonly Platform Phone = new(IsCompanion: true);

    private readonly TestUi _ui = new();
    private readonly SettingsService _settings = new(null, TimeProvider.System);

    public void Dispose()
    {
        _ui.Dispose();
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
    }

    [AvaloniaFact]
    public async Task A_phone_shows_the_map_or_a_page()
    {
        var (window, shell, view) = await OpenAsync(360, 640);
        var model = shell.Companion!;
        Assert.Null(window.FindDescendantOfType<ShellView>());
        Assert.Null(window.FindDescendantOfType<DockingLayout>());
        Assert.Equal([Strings.PanelMap, Strings.PanelRoute, Strings.PanelKills, Strings.CompanionMore], model.Tabs.Select(tab => tab.Name));
        Assert.NotNull(view.FindDescendantOfType<MapControl>());
        Assert.False(Frame(view).IsVisible);

        Tap(window, TabButton(view, Strings.PanelKills));
        Assert.Equal(("kills", PagePlace.Everything), (model.PageId, model.Place));
        Assert.Null(view.FindDescendantOfType<MapControl>());
        Assert.False(model.Map.IsShown);
        Assert.True(shell.Panels.Find("kills")!.Content.IsShown);
        Assert.Equal([Strings.PanelKills], model.Tabs.Where(tab => tab.IsCurrent).Select(tab => tab.Name));

        // Any request to show something on the map brings the map back.
        shell.Navigation.ShowSystem(TestApp.Jita);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(model.PageId);
        Assert.NotNull(view.FindDescendantOfType<MapControl>());
        Assert.False(shell.Panels.Find("kills")!.Content.IsShown);
        window.Close();
    }

    [Fact]
    public void Alerts_that_need_logs_are_not_offered_but_kept()
    {
        var app = new TestApp(null, Phone);
        var panel = app.Options<AlertsViewModel>("alerts");
        int all = new AlertSettings().ActiveRules.Count;
        Assert.All(panel.Rules, rule => Assert.Equal(AlertTrigger.Kill, rule.Rule.Trigger));
        Assert.NotEmpty(panel.Rules);

        panel.AddRuleCommand.Execute(null);
        Assert.Equal([AlertTrigger.Kill], panel.Rules[^1].Triggers.Select(choice => choice.Value));
        Assert.Equal(all + 1, app.Settings.Current.Alerts.ActiveRules.Count);
    }

    [AvaloniaFact]
    public async Task Without_windows_a_view_holds_the_app_and_another_one_can_take_over()
    {
        var main = _ui.Start(run => new MainWindowViewModel("", _settings, new FakeServices(), Phone, run));
        var window = new Window { Width = 360, Height = 640, Content = new MainView { DataContext = main } };
        window.Show();
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Strings.Loading);
        await main.LoadAsync(ShippedMapData.Load, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.FindDescendantOfType<MapControl>());

        // Android has discarded the screen and created a new one.
        window.Content = new MainView { DataContext = main };
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.FindDescendantOfType<MapControl>());
        window.Close();
    }

    [AvaloniaFact]
    public async Task A_tap_on_a_system_opens_its_details_from_the_bottom_and_one_beside_it_closes_them()
    {
        var (window, shell, view) = await OpenAsync(360, 640);
        var model = shell.Companion!;
        shell.Navigation.ShowSystem(TestApp.Jita);
        Dispatcher.UIThread.RunJobs();
        var map = view.FindDescendantOfType<MapControl>()!;
        Settle(map);
        shell.Navigation.Select(null);

        var middle = new Point(map.Bounds.Width / 2, map.Bounds.Height / 2);
        Touch(window, map.TranslatePoint(middle, window)!.Value);
        Assert.Equal(TestApp.Jita, shell.Navigation.Selected);
        Assert.Equal((PagePlace.Sheet, true), (model.Place, model.IsMapShown));
        var frame = Frame(view);
        double body = view.FindControl<Grid>("Body")!.Bounds.Height;
        Assert.Equal(body * CompanionView.SmallSheet, frame.Bounds.Height, 1.0);

        // The system is not hidden by the sheet it opened.
        var pixel = map.Navigator!.Camera.ToView(map.Navigator.Geometry.Layout.Points[map.Navigator.SelectedIndex], map.Navigator.View);
        Assert.True(map.TranslatePoint(new(pixel.X, pixel.Y), view)!.Value.Y < frame.TranslatePoint(default, view)!.Value.Y);

        shell.Navigation.Select(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(PagePlace.Nowhere, model.Place);
        window.Close();
    }

    [AvaloniaFact]
    public async Task The_sheet_can_be_dragged_and_tapped_larger_and_closed()
    {
        var (window, shell, view) = await OpenAsync(360, 640);
        shell.Navigation.Select(TestApp.Jita);
        shell.Navigation.ShowPanel("details");
        Dispatcher.UIThread.RunJobs();
        var frame = Frame(view);
        double body = view.FindControl<Grid>("Body")!.Bounds.Height;

        Drag(window, Head(view), -body * 0.45);
        Assert.Equal(body * CompanionView.LargeSheet, frame.Bounds.Height, 1.0);
        Touch(window, Head(view));
        Assert.Equal(body * CompanionView.SmallSheet, frame.Bounds.Height, 1.0);
        Tap(window, view.FindControl<Button>("SizeButton")!);
        Assert.Equal(body * CompanionView.LargeSheet, frame.Bounds.Height, 1.0);
        Tap(window, view.FindControl<Button>("SizeButton")!);
        Drag(window, Head(view), body * 0.35);
        Assert.Equal(PagePlace.Nowhere, shell.Companion!.Place);
        Assert.Equal(TestApp.Jita, shell.Navigation.Selected);
        window.Close();
    }

    [AvaloniaFact]
    public async Task A_tablet_shows_a_page_beside_the_map_that_can_be_hidden()
    {
        var (window, shell, view) = await OpenAsync(1000, 700);
        var model = shell.Companion!;
        Assert.Equal([Strings.PanelDetails, Strings.PanelRoute, Strings.PanelKills, Strings.CompanionMore], model.Tabs.Select(tab => tab.Name));
        double whole = view.FindDescendantOfType<MapControl>()!.Bounds.Width;

        Tap(window, TabButton(view, Strings.PanelRoute));
        Assert.Equal(PagePlace.Beside, model.Place);
        Assert.True(view.FindDescendantOfType<MapControl>()!.Bounds.Width < whole - 300);
        Tap(window, TabButton(view, Strings.PanelRoute));
        Assert.Equal(PagePlace.Nowhere, model.Place);
        Assert.Equal(whole, view.FindDescendantOfType<MapControl>()!.Bounds.Width);

        // After turning to portrait, the details become a sheet, and other pages take up the whole screen.
        shell.Navigation.Select(TestApp.Jita);
        shell.Navigation.ShowPanel("details");
        window.Width = 500;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(PagePlace.Sheet, model.Place);
        shell.Navigation.ShowPanel("kills");
        Assert.Equal(PagePlace.Everything, model.Place);
        window.Width = 1000;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((PagePlace.Beside, true), (model.Place, model.IsMapShown));
        Assert.NotNull(view.FindDescendantOfType<MapControl>());
        window.Close();
    }

    [AvaloniaFact]
    public async Task Everything_else_is_behind_more_and_back_leads_out_again()
    {
        var (window, shell, view) = await OpenAsync(360, 640);
        var model = shell.Companion!;
        var other = shell.Panels.Available.Select(panel => panel.Id).ToList();

        // Nothing that needs EVE's logs, separate windows or a large screen.
        Assert.Equal(["bookmarks", "camps", "conflicts", "connections", "details", "fleet", "hubs", "jumps", "kills", "map", "route", "signatures", "sovereignty"], other.Order());
        Assert.DoesNotContain(shell.Options.Tabs, tab => tab.Id is "workspaces" or "overlay" or "setup" or "game-log");

        Tap(window, TabButton(view, Strings.CompanionMore));
        var list = view.GetVisualDescendants().OfType<ItemsControl>().Single(list => list.Name == "MoreList");
        Tap(window, list.GetVisualDescendants().OfType<Button>().Single(button => ((PanelMenuItem)button.DataContext!).Name == Strings.PanelCamps));
        Assert.Equal(("camps", true), (model.PageId, model.CanGoBack));
        Assert.Equal([Strings.CompanionMore], model.Tabs.Where(tab => tab.IsCurrent).Select(tab => tab.Name));

        Tap(window, view.FindControl<Button>("BackButton")!);
        Assert.Equal(CompanionViewModel.MoreId, model.PageId);
        Assert.True(model.GoBack());
        Assert.Null(model.PageId);
        Assert.False(model.GoBack());
        shell.Find.OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var input = view.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "Input");
        Assert.InRange(input.TranslatePoint(default, view)!.Value.X, 0, 40);
        Assert.InRange(input.TranslatePoint(new(input.Bounds.Width, 0), view)!.Value.X, 320, 360);
        Assert.True(model.GoBack());
        Assert.False(shell.Find.IsOpen);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Options_and_characters_are_pages_and_not_windows()
    {
        var (window, shell, view) = await OpenAsync(360, 640);
        shell.Navigation.ShowOptions("colours");
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(window.OwnedWindows);
        Assert.True(shell.Options.IsOpen);
        var options = view.FindDescendantOfType<OptionsView>()!;
        Assert.False(options.FindControl<ListBox>("TabList")!.IsVisible);
        Assert.True(options.FindControl<ComboBox>("TabBox")!.IsEffectivelyVisible);

        shell.OpenCharactersCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(window.OwnedWindows);
        Assert.Equal((false, true), (shell.Options.IsOpen, shell.Characters.IsOpen));
        Assert.NotNull(view.FindDescendantOfType<CharacterWindowView>());
        shell.Companion!.GoBack();
        Assert.False(shell.Characters.IsOpen);

        // A change of language recreates the view, on the same page.
        shell.Navigation.ShowOptions("general");
        var main = (MainWindowViewModel)window.DataContext!;
        _settings.Change(s => s with { Language = "de" });
        for (int i = 0; i < 500 && main.Shell == shell; i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        Dispatcher.UIThread.RunJobs();
        Assert.NotSame(shell, main.Shell);
        Assert.Equal((CompanionViewModel.OptionsId, "general"), (main.Shell!.Companion!.PageId, main.Shell.Options.Selected.Id));
        Assert.Equal("Mehr", main.Shell.Companion.Tabs[^1].Name);
        Assert.NotNull(window.FindDescendantOfType<OptionsView>());
        window.Close();
    }

    [AvaloniaFact]
    public async Task Two_fingers_zoom_and_move_the_map_and_pick_nothing()
    {
        var (window, shell, view) = await OpenAsync(360, 640);
        shell.Navigation.ShowSystem(TestApp.Jita);
        Dispatcher.UIThread.RunJobs();
        var map = view.FindDescendantOfType<MapControl>()!;
        Settle(map);
        shell.Navigation.Select(null);
        var navigator = map.Navigator!;
        float scale = navigator.Camera.Scale;
        Point At(double x, double y) => map.TranslatePoint(new((map.Bounds.Width / 2) + x, (map.Bounds.Height / 2) + y), window)!.Value;

        var one = window.TouchBegin(At(-40, 0));
        var two = window.TouchBegin(At(40, 0));
        window.TouchMove(one, At(-60, 0));
        window.TouchMove(two, At(60, 0));
        Assert.Equal(scale * 1.5f, navigator.Camera.Scale, scale * 0.01f);

        // Whatever was in the middle is still there.
        var jita = navigator.Camera.ToView(navigator.Geometry.Layout.Points[navigator.Scene.IndexOf(TestApp.Jita)], navigator.View);
        Assert.Equal(navigator.View.Width / 2, jita.X, 1f);

        // Lifting one finger and continuing with the other does not make the map jump.
        window.TouchEnd(two, At(60, 0));
        var before = navigator.Camera.Centre;
        window.TouchMove(one, At(-50, 0));
        Assert.Equal(before.X - (10 / navigator.Camera.Scale), navigator.Camera.Centre.X, 0.5f / navigator.Camera.Scale);
        window.TouchEnd(one, At(-50, 0));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(shell.Navigation.Selected);
        Assert.Null(shell.Companion!.PageId);
        window.Close();
    }

    public static TheoryData<string, string> Pages => new MatrixTheoryData<string, string>(
        ["map", "details", "route", "kills", "more", "options:general", "options:map", "options:colours", "options:alerts", "options:sharing", "options:about", "characters", "bookmarks", "sovereignty", "conflicts"], ["en", "de", "ru"]);

    [AvaloniaTheory]
    [MemberData(nameof(Pages))]
    public async Task Every_button_is_on_the_screen_of_a_phone(string page, string language)
    {
        _settings.Change(s => s with { Appearance = new(Density: InterfaceDensity.Touch) });
        var (window, shell, view) = await OpenAsync(360, 640, language);
        ((SmtxApplication)Application.Current!).ApplyLook(_settings.Current);
        shell.Navigation.Select(TestApp.Jita);
        if (page.StartsWith("options:", StringComparison.Ordinal))
        {
            string id = page["options:".Length..];
            shell.Navigation.ShowOptions(id);
            Assert.Equal(id, shell.Options.Selected.Id);
        }
        else
        {
            shell.Companion!.Show(page == "map" ? null : page);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.All(view.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.Bounds.Width > 0), button =>
        {
            Assert.True(button.TranslatePoint(new(button.Bounds.Width, 0), view)!.Value.X <= 361, $"{button.Name} {button.Content} does not fit");
            Assert.True(button.TranslatePoint(default, view)!.Value.X >= -1, $"{button.Name} {button.Content} starts outside");
        });
        window.Close();
        ((SmtxApplication)Application.Current!).ApplyLook(new AppSettings());
    }

    private async Task<(MainWindow Window, ShellViewModel Shell, CompanionView View)> OpenAsync(double width, double height, string? language = "en")
    {
        _settings.Change(s => s with { Language = language });
        var main = _ui.Start(run => new MainWindowViewModel("1.2.3", _settings, new FakeServices(), Phone, run));
        var window = new MainWindow(main, _settings) { Width = width, Height = height };
        window.Show();
        await main.LoadAsync(ShippedMapData.Load, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        return (window, main.Shell!, window.FindDescendantOfType<CompanionView>()!);
    }

    private static Border Frame(CompanionView view) => view.FindControl<Border>("PageFrame")!;

    /// <summary>A point on the sheet's header that is not on a button.</summary>
    private static Point Head(CompanionView view) => view.FindControl<Border>("Grip")!.TranslatePoint(new(20, 2), view)!.Value;

    private static Button TabButton(CompanionView view, string name) =>
        view.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && button.DataContext is CompanionTab tab && tab.Name == name);

    private static void Settle(MapControl map)
    {
        map.Navigator!.Advance(TimeSpan.Zero);
        map.Navigator.Advance(TimeSpan.FromSeconds(5));
    }

    private static void Tap(Window window, Control control) => Touch(window, control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value);

    private static void Touch(Window window, Point at)
    {
        var finger = window.TouchBegin(at);
        window.TouchEnd(finger, at);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Drag(Window window, Point from, double down)
    {
        var finger = window.TouchBegin(from);
        for (int i = 1; i <= 10; i++)
        {
            window.TouchMove(finger, from + new Point(0, down * i / 10));
        }

        window.TouchEnd(finger, from + new Point(0, down));
        Dispatcher.UIThread.RunJobs();
    }
}
