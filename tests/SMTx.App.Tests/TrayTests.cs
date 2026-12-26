using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Alerts;
using SMTx.App.Docking;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Options;
using SMTx.App.Settings;
using SMTx.App.Tests.Overlay;
using SMTx.App.Updates;

namespace SMTx.App.Tests;

/// <summary>A tray that can go away.</summary>
internal sealed class FakeTray : ITray
{
    public bool IsThere { get; set; } = true;

    public bool HasPicture { get; private set; }

    public Action? Open { get; private set; }

    public Action? Quit { get; private set; }

    public IDisposable? Show(string openText, string quitText, Action open, Action quit)
    {
        if (!IsThere)
        {
            return null;
        }

        (HasPicture, Open, Quit) = (true, open, quit);
        return new Picture(this);
    }

    private sealed class Picture(FakeTray tray) : IDisposable
    {
        public void Dispose() => tray.HasPicture = false;
    }
}

public sealed class TrayTests : IDisposable
{
    private readonly TestUi _ui = new();
    private readonly SettingsService _settings = new(null, TimeProvider.System);
    private readonly FakeOverlayPlatform _platform = new();
    private readonly FakeOverlayHost _overlays = new();
    private readonly FakeTray _tray = new();

    public void Dispose() => _ui.Dispose();

    [AvaloniaFact]
    public void The_window_stays_on_top_only_when_asked_and_at_once()
    {
        var (window, _) = Open(new());
        Assert.False(window.Topmost);

        _settings.Change(s => s with { Desktop = new(OnTop: true) });
        Assert.True(window.Topmost);
        window.Close();

        var (again, _) = Open(new(OnTop: true));
        Assert.True(again.Topmost);
        again.Close();
    }

    [AvaloniaFact]
    public async Task Closing_to_the_tray_hides_the_window_and_leaves_the_overlays()
    {
        var (window, main) = Open(new(CloseToTray: true));
        await LoadAsync(main);
        main.Shell!.ToggleOverlayCommand.Execute(null);
        window.WindowState = WindowState.Maximized;

        window.Close();

        Assert.Equal((false, true, 1), (window.IsVisible, _tray.HasPicture, _overlays.Windows.Count(open => !open.IsClosed)));
        Assert.True(_settings.Current.Window!.Maximised); // remembered, in case the app never gets to end properly

        _tray.Open!();
        Assert.Equal((true, WindowState.Maximized, false), (window.IsVisible, window.WindowState, _tray.HasPicture));

        window.Close();
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        _tray.Quit!();
        Assert.True(closed);
        Assert.False(_tray.HasPicture);
        Assert.All(_overlays.Windows, open => Assert.True(open.IsClosed));
        Assert.True(_settings.Current.Overlay!.Window(OverlayService.Active).IsOpen); // it opens with the next start
    }

    [AvaloniaFact]
    public async Task Quit_in_the_menu_ends_the_app_even_when_closing_would_hide_it()
    {
        var (window, main) = Open(new(CloseToTray: true));
        await LoadAsync(main);
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        main.Shell!.QuitCommand.Execute(null);

        Assert.True(closed);
        Assert.False(_tray.HasPicture);
    }

    [AvaloniaFact]
    public void Minimising_hides_only_when_asked_and_a_toast_brings_the_window_back()
    {
        var (window, _) = Open(new());
        window.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.IsVisible);
        window.ComeBack();
        Assert.Equal(WindowState.Normal, window.WindowState);

        _settings.Change(s => s with { Desktop = new(MinimiseToTray: true) });
        window.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((false, true), (window.IsVisible, _tray.HasPicture));

        using var toasts = new ToastNotifier(() => window, TimeProvider.System);
        toasts.Notify("Tama", "3 hostiles", true, () => { });
        var toast = toasts.Shown[0];
        Dispatcher.UIThread.RunJobs();
        toast.MouseDown(new(20, 20), MouseButton.Left);
        toast.MouseUp(new(20, 20), MouseButton.Left);
        Assert.Equal((true, WindowState.Normal, false), (window.IsVisible, window.WindowState, _tray.HasPicture));
        window.Close();
    }

    [AvaloniaFact]
    public void Without_a_tray_the_window_closes_and_minimises_as_usual()
    {
        _tray.IsThere = false;
        var (window, _) = Open(new(MinimiseToTray: true, CloseToTray: true));
        window.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.IsVisible);

        bool closed = false;
        window.Closed += (_, _) => closed = true;
        window.Close();
        Assert.True(closed);
    }

    [AvaloniaFact]
    public async Task Panels_in_windows_of_their_own_hide_and_come_back_too()
    {
        _settings.Change(s => s with
        {
            Layout = new SavedLayout(
                new SavedArea(AreaKind.Tabs, 1, Panels: ["map"], IsMain: true),
                [new SavedPanelWindow(100, 100, 500, 400, new SavedArea(AreaKind.Tabs, 1, Panels: ["details"], IsMain: true))]),
        });
        var (window, main) = Open(new(CloseToTray: true));
        await LoadAsync(main);
        var layout = window.FindDescendantOfType<DockingLayout>()!;
        var panel = Assert.Single(layout.PanelWindows);

        window.Close();
        Assert.False(panel.IsVisible);
        _tray.Open!();

        Assert.True(panel.IsVisible);
        Assert.Contains("details", layout.OpenPanels);

        // "Quit" in the menu of the tray, while all of them are hidden.
        bool closed = false;
        panel.Closed += (_, _) => closed = true;
        window.Close();
        _tray.Quit!();
        Assert.True(closed);
        Assert.Single(_settings.Current.Layout!.Windows!);
    }

    [AvaloniaFact]
    public async Task The_options_hide_and_come_back_too()
    {
        var (window, main) = Open(new(CloseToTray: true));
        await LoadAsync(main);
        main.Shell!.Navigation.ShowOptions();
        var options = Assert.Single(window.OwnedWindows.OfType<OptionsWindow>());

        window.Close();
        Assert.False(options.IsVisible);
        _tray.Open!();
        Assert.True(options.IsVisible);

        bool closed = false;
        options.Closed += (_, _) => closed = true;
        window.Close();
        _tray.Quit!();
        Assert.True(closed);
    }

    [Fact]
    public void The_options_say_when_there_is_no_tray()
    {
        Assert.False(new GeneralOptionsViewModel("general", _settings, Platform.Nothing, Update()).HasTray);
        var options = new GeneralOptionsViewModel("general", _settings, new Platform(Tray: _tray), Update()) { OnTop = true, CloseToTray = true };
        Assert.True(options.HasTray);
        Assert.Equal(new DesktopSettings(OnTop: true, CloseToTray: true), _settings.Current.Desktop);
    }

    private UpdateViewModel Update() => new(new UpdateService(null, "1.2.3", _settings, TimeProvider.System, run => run()), new FakeServices());

    private static async Task LoadAsync(MainWindowViewModel main)
    {
        await main.LoadAsync(ShippedMapData.Load, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
    }

    private (MainWindow Window, MainWindowViewModel Main) Open(DesktopSettings desktop)
    {
        _settings.Change(s => s with { Desktop = desktop, Language = "en" });
        var main = _ui.Start(run => new MainWindowViewModel("1.2.3", _settings, new FakeServices(), new Platform(Overlays: _platform, Tray: _tray), run, overlayHost: _overlays));
        var window = new MainWindow(main, _settings, _tray);
        window.Show();
        return (window, main);
    }
}
