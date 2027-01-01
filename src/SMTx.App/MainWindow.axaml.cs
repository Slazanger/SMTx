using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Characters;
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
    private readonly SideWindow[] _sides;
    private bool _isQuitting;
    private ShellViewModel? _shell;

    /// <param name="tray">The tray that the window can hide in. Null if there is none.</param>
    public MainWindow(MainWindowViewModel model, SettingsService settings, ITray? tray = null)
    {
        (_settings, _tray) = (settings, tray);
        _sides = [new(this, shell => shell.Options, () => new OptionsWindow()), new(this, shell => shell.Characters, () => new CharacterWindow())];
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

    /// <summary>The shortcut for the find box: Ctrl+K, or Cmd+K on a Mac.</summary>
    public KeyGesture FindGesture => new(Key.K, this.GetPlatformSettings()?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control);

    private DesktopSettings Behaviour => _settings.Current.Desktop;

    /// <summary>Shows the window again as it was before it was minimised or hidden in the tray.</summary>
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
            Array.ForEach(_sides, side => side.ComeBack());
        }

        _trayPicture?.Dispose();
        _trayPicture = null;
        Activate();
    }

    /// <summary>Quits the app, even where closing the window would only hide it.</summary>
    public void Quit()
    {
        _isQuitting = true;
        Close();
    }

    /// <summary>Handles shortcuts that work everywhere in the app, including in separate windows.</summary>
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

        // The operating system can change this too, for example with the green button on a Mac.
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

                // Not immediately, because the system is still in the middle of minimising.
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

        // Do not hide when the system is shutting down or the whole app is told to quit.
        if (Behaviour.CloseToTray && !_isQuitting && e.CloseReason == WindowCloseReason.WindowClosing && HideInTray())
        {
            e.Cancel = true;
            return;
        }

        Remember();
        Array.ForEach(_sides, side => side.Close());
        (DataContext as MainWindowViewModel)?.CloseOverlays();
        _trayPicture?.Dispose();
        _trayPicture = null;
        _settings.Save();
    }

    /// <summary>Hides the window and its panels' windows. Everything keeps running: logs, alerts and overlays.</summary>
    /// <returns>False if there is no tray, because nothing could then bring the window back.</returns>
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

        // Save now, because the window may never be shown again, for example after a power cut.
        Remember();
        _hiddenToo = this.FindDescendantOfType<ShellView>()?.PanelWindows ?? [];
        foreach (var window in _hiddenToo)
        {
            window.Hide();
        }

        Array.ForEach(_sides, side => side.Hide());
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
            // While maximised, the size is that of the screen, so keep the previous one.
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
        if (shell.IsCompanion)
        {
            return; // companion layouts show these as pages
        }

        foreach (var side in _sides)
        {
            side.Watch(shell);
        }
    }

    /// <summary>Leaving full screen returns the window to its previous state, even if that was maximised.</summary>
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

    /// <summary>A window beside the main one. It is hidden, shown and closed together with it.</summary>
    /// <param name="modelOf">Gets the window's view model. Every shell has its own.</param>
    private sealed class SideWindow(MainWindow owner, Func<ShellViewModel, ISideWindow> modelOf, Func<Window> make)
    {
        private Window? _window;

        public void Watch(ShellViewModel shell)
        {
            var model = modelOf(shell);
            model.Requested += () =>
            {
                if (shell == owner._shell)
                {
                    Show(model);
                    _window!.Activate();
                }
            };

            // The language was changed in the options: the window stays where it is, with new texts.
            if (model.IsOpen)
            {
                Show(model);
            }
        }

        public void Hide() => _window?.Hide();

        public void ComeBack() => _window?.Show(owner);

        public void Close() => _window?.Close();

        private void Show(ISideWindow model)
        {
            if (_window is not null)
            {
                _window.DataContext = model;
                return;
            }

            _window = make();
            (_window.DataContext, _window.Icon) = (model, owner.Icon);
            _window.AddHandler(KeyDownEvent, (_, e) => owner.HandleShortcut(e), RoutingStrategies.Tunnel);
            _window.Closed += (_, _) =>
            {
                _window = null;
                if (owner._shell is { } shell)
                {
                    modelOf(shell).Close();
                }
            };
            _window.Show(owner);
        }
    }
}
