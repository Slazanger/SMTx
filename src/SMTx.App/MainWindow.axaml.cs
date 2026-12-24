using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Settings;
using SMTx.App.Shell;

namespace SMTx.App;

public sealed partial class MainWindow : Window
{
    private readonly SettingsService _settings;
    private WindowState _beforeFullScreen;
    private ShellViewModel? _shell;

    public MainWindow(MainWindowViewModel model, SettingsService settings)
    {
        _settings = settings;
        InitializeComponent();
        DataContext = model;
        if (settings.Current.Window is { } size)
        {
            (Width, Height) = (Math.Max(size.Width, MinWidth), Math.Max(size.Height, MinHeight));
            WindowState = size.Maximised ? WindowState.Maximized : WindowState.Normal;
        }

        AddHandler(KeyDownEvent, (_, e) => HandleShortcut(e), RoutingStrategies.Tunnel);
        settings.Failed += text => Dispatcher.UIThread.Post(() => model.Notify(text));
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
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        this.FindDescendantOfType<ShellView>()?.SaveLayout();
        (DataContext as MainWindowViewModel)?.SaveViews();
        (DataContext as MainWindowViewModel)?.CloseOverlays();
        var state = WindowState == WindowState.FullScreen ? _beforeFullScreen : WindowState;
        var last = _settings.Current.Window;
        _settings.Change(s => s with
        {
            // While maximised, the size is that of the screen. Keep the one from before.
            Window = state == WindowState.Normal && WindowState == WindowState.Normal
                ? new SavedWindowSize(Width, Height, false)
                : new SavedWindowSize(last?.Width ?? 1400, last?.Height ?? 900, state == WindowState.Maximized),
        });
        _settings.Save();
    }

    private void Watch(ShellViewModel? shell)
    {
        if (shell is null)
        {
            return;
        }

        shell.IsFullScreen = WindowState == WindowState.FullScreen;
        shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.IsFullScreen) && shell == _shell)
            {
                ShowFullScreen(shell.IsFullScreen);
            }
        };
        _shell = shell;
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
