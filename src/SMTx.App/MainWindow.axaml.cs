using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Options;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Shell;

namespace SMTx.App;

public sealed partial class MainWindow : Window
{
    private readonly SettingsService _settings;
    private readonly ITray? _tray;
    private WindowState _beforeFullScreen, _beforeMinimised;
    private IDisposable? _trayPicture;
    private IReadOnlyList<Window> _hiddenToo = [];
    private OptionsWindow? _options;
    private bool _isQuitting;
    private ShellViewModel? _shell;

    /// <param name="tray">Where the window can hide. Null for nowhere.</param>
    public MainWindow(MainWindowViewModel model, SettingsService settings, ITray? tray = null)
    {
        (_settings, _tray) = (settings, tray);
        InitializeComponent();
        DataContext = model;
        using (var picture = new MemoryStream(AppPicture.Draw(256)))
        {
            Icon = new WindowIcon(picture);
        }

        if (settings.Current.Window is { } size)
        {
            (Width, Height) = (Math.Max(size.Width, MinWidth), Math.Max(size.Height, MinHeight));
            WindowState = size.Maximised ? WindowState.Maximized : WindowState.Normal;
        }

        AddHandler(KeyDownEvent, (_, e) => HandleShortcut(e), RoutingStrategies.Tunnel);
        Topmost = Behaviour.OnTop;
        settings.Changed += _ => Topmost = Behaviour.OnTop;
        settings.Failed += text => Dispatcher.UIThread.Post(() => model.Notify(text));
        model.QuitRequested += Quit;
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.Shell))
            {
                Watch(model.Shell);
            }
        };
    }

    // For the designer.
    public MainWindow()
        : this(new MainWindowViewModel("", new SettingsService(null, TimeProvider.System), new SystemServices(), Platform.Nothing, run => run()), new SettingsService(null, TimeProvider.System))
    {
    }

    /// <summary>Opens the find box: Ctrl+K, or Cmd+K on a Mac.</summary>
    public KeyGesture FindGesture => new(Key.K, this.GetPlatformSettings()?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control);

    private DesktopSettings Behaviour => _settings.Current.Desktop ?? new();

    /// <summary>Shows the window again, from the tray or minimised, as it was before.</summary>
    public void ComeBack()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _beforeMinimised;
        }

        if (!IsVisible)
        {
            Show();
            foreach (var window in _hiddenToo)
            {
                window.Show();
            }

            _hiddenToo = [];
            _options?.Show(this);
        }

        _trayPicture?.Dispose();
        _trayPicture = null;
        Activate();
    }

    /// <summary>Ends the app, also where closing the window would only hide it.</summary>
    public void Quit()
    {
        _isQuitting = true;
        Close();
    }

    /// <summary>Shortcuts that work everywhere in the app, also in windows of their own.</summary>
    public void HandleShortcut(KeyEventArgs e)
    {
        if (_shell is not { } shell)
        {
            return;
        }

        if (FindGesture.Matches(e))
        {
            Activate();
            shell.Find.Open();
            e.Handled = true;
        }
        else if (e.Key == Key.F11 && e.KeyModifiers == KeyModifiers.None)
        {
            shell.IsFullScreen = !shell.IsFullScreen;
            e.Handled = true;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // The operating system can do this too, such as with the green button on a Mac.
        if (change.Property == WindowStateProperty)
        {
            if (change.GetNewValue<WindowState>() == WindowState.FullScreen)
            {
                _beforeFullScreen = change.GetOldValue<WindowState>();
            }

            _shell?.IsFullScreen = change.GetNewValue<WindowState>() == WindowState.FullScreen;
            if (change.GetNewValue<WindowState>() == WindowState.Minimized)
            {
                _beforeMinimised = change.GetOldValue<WindowState>();

                // Not at once: the system is still in the middle of it.
                Dispatcher.UIThread.Post(() =>
                {
                    if (Behaviour.MinimiseToTray && WindowState == WindowState.Minimized && IsVisible)
                    {
                        HideInTray();
                    }
                });
            }
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        // Not when the system shuts down or the whole app is told to end.
        if (Behaviour.CloseToTray && !_isQuitting && e.CloseReason == WindowCloseReason.WindowClosing && HideInTray())
        {
            e.Cancel = true;
            return;
        }

        Remember();
        _options?.Close();
        (DataContext as MainWindowViewModel)?.CloseOverlays();
        _trayPicture?.Dispose();
        _trayPicture = null;
        _settings.Save();
    }

    /// <summary>Hides the window with those of its panels. Everything goes on: logs, alerts and overlays.</summary>
    /// <returns>False if there is no tray, so that nothing could bring the window back.</returns>
    private bool HideInTray()
    {
        if (!IsVisible)
        {
            return true;
        }

        _trayPicture ??= _tray?.Show(Strings.TrayOpen, Strings.Quit, ComeBack, Quit);
        if (_trayPicture is null)
        {
            return false;
        }

        // Nobody may come back, such as after a power cut.
        Remember();
        _hiddenToo = this.FindDescendantOfType<ShellView>()?.PanelWindows ?? [];
        foreach (var window in _hiddenToo)
        {
            window.Hide();
        }

        _options?.Hide();
        Hide();
        return true;
    }

    private void Remember()
    {
        this.FindDescendantOfType<ShellView>()?.SaveLayout();
        (DataContext as MainWindowViewModel)?.SaveViews();
        var shown = WindowState == WindowState.Minimized ? _beforeMinimised : WindowState;
        var state = shown == WindowState.FullScreen ? _beforeFullScreen : shown;
        var last = _settings.Current.Window;
        _settings.Change(s => s with
        {
            // While maximised, the size is that of the screen. Keep the one from before.
            Window = state == WindowState.Normal && WindowState == WindowState.Normal
                ? new SavedWindowSize(Width, Height, false)
                : new SavedWindowSize(last?.Width ?? 1400, last?.Height ?? 900, state == WindowState.Maximized),
        });
    }

    private void Watch(ShellViewModel? shell)
    {
        if (shell is null)
        {
            return;
        }

        shell.IsFullScreen = WindowState == WindowState.FullScreen;
        shell.QuitRequested += Quit;
        shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.IsFullScreen) && shell == _shell)
            {
                ShowFullScreen(shell.IsFullScreen);
            }
        };
        _shell = shell;
        shell.Options.Requested += () =>
        {
            if (shell == _shell)
            {
                ShowOptions(shell.Options);
                _options!.Activate();
            }
        };

        // Another language, chosen in the options: they stay where they are, with new texts.
        if (shell.Options.IsOpen)
        {
            ShowOptions(shell.Options);
        }
    }

    private void ShowOptions(OptionsViewModel options)
    {
        if (_options is not null)
        {
            _options.DataContext = options;
            return;
        }

        _options = new OptionsWindow { DataContext = options, Icon = Icon };
        _options.AddHandler(KeyDownEvent, (_, e) => HandleShortcut(e), RoutingStrategies.Tunnel);
        _options.Closed += (_, _) =>
        {
            _options = null;
            _shell?.Options.Close();
        };
        _options.Show(this);
    }

    /// <summary>Leaving full screen goes back to how the window was, also when that was maximised.</summary>
    private void ShowFullScreen(bool on)
    {
        if (on && WindowState != WindowState.FullScreen)
        {
            WindowState = WindowState.FullScreen;
        }
        else if (!on && WindowState == WindowState.FullScreen)
        {
            WindowState = _beforeFullScreen;
        }
    }
}
