using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using SMTx.App.Alerts;
using SMTx.App.Companion;
using SMTx.App.Docking;
using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Overlay;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.Eve.Web;

namespace SMTx.App;

/// <param name="settingsFolder">Where to keep the player's settings. Null keeps nothing.</param>
/// <param name="platform">The capabilities of this device.</param>
/// <param name="refusal">Why the app cannot run at the moment, shown in place of everything else. Null if it can.</param>
public sealed partial class SmtxApplication(string? settingsFolder, Platform platform, Func<string>? refusal = null) : Application
{
    private ThemeApplier? _look;

    // For the previewer and for tests, which create their own windows.
    public SmtxApplication()
        : this(null, Platform.Nothing)
    {
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        DataTemplates.Add(DockingLayout.PanelTemplate);

        // Not in XAML: templates there reuse a view for the next view model of the same type, with its texts still in the old language.
        DataTemplates.Add(new FuncDataTemplate<ShellViewModel>((shell, _) => shell?.IsCompanion == true ? new CompanionView() : new ShellView()));
        DataTemplates.Add(new FuncDataTemplate<OptionsViewModel>((_, _) => new OptionsView()));
        ApplyLook(new AppSettings());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime refused && refusal is not null)
        {
            refused.MainWindow = new RefusalWindow { DataContext = refusal() };
        }
        else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = OpenSettings();
            var services = new SystemServices();
            var toasts = new ToastNotifier(() => services.Window as Window, TimeProvider.System);
            var main = new MainWindowViewModel(MainWindowViewModel.ReadVersion(), settings, services, platform, run => Dispatcher.UIThread.Post(run),
                toasts, () => services.Window?.TryGetPlatformHandle()?.Handle ?? 0, WebSender.CreateHttp(), platform.Overlays is { } overlays ? new OverlayWindows(overlays) : null);
            var window = new MainWindow(main, settings, platform.Tray);
            if (platform.IsCompanion && settings.Current.Window is null)
            {
                (window.Width, window.Height) = (400, 800); // about the size of a phone
            }

            services.Window = window;
            var closing = new CancellationTokenSource();
            desktop.Exit += (_, _) =>
            {
                closing.Cancel();
                main.Dispose();
                toasts.Dispose();
                settings.Dispose();
            };
            desktop.MainWindow = window;
            window.Opened += Load;

            platform.SingleInstance?.WhenCalled(() => Dispatcher.UIThread.Post(window.ComeBack));

            // The app's icon was clicked in the Dock on a Mac.
            if (this.TryGetFeature<IActivatableLifetime>() is { } activation)
            {
                activation.Activated += (_, e) =>
                {
                    if (e.Kind == ActivationKind.Reopen)
                    {
                        window.ComeBack();
                    }
                };
            }

            // Only once: a window restored from the tray raises Opened again.
            async void Load(object? sender, EventArgs e)
            {
                window.Opened -= Load;
                Trace.TraceInformation($"Screens: {string.Join(", ", window.Screens.All.Select(screen => FormattableString.Invariant($"{screen.Bounds.Width}x{screen.Bounds.Height} at {screen.Scaling:0.##}")))}. Text size {FormattableString.Invariant($"{settings.Current.TextSize:0.##}")}.");
                await main.LoadAsync(ShippedMapData.Load, closing.Token);
            }
        }

        else if (ApplicationLifetime is ISingleViewApplicationLifetime page && refusal is not null)
        {
            page.MainView = new TextBlock { Text = refusal(), TextWrapping = TextWrapping.Wrap, Margin = new(20), MaxWidth = 460, VerticalAlignment = VerticalAlignment.Center };
        }

        else if (ApplicationLifetime is IActivityApplicationLifetime or ISingleViewApplicationLifetime)
        {
            ShowOnDevice();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private SettingsService OpenSettings()
    {
        var settings = new SettingsService(settingsFolder, TimeProvider.System);
        if (platform.IsCompanion && settings.Current.Appearance is null)
        {
            settings.Change(s => s with { Appearance = new(Density: InterfaceDensity.Touch) });
        }

        ApplyLook(settings.Current);
        settings.Changed += _ => ApplyLook(settings.Current);
        return settings;
    }

    /// <summary>Phones and browsers have no windows, and do not announce when the app ends. So it saves whenever the player leaves it.</summary>
    private async void ShowOnDevice()
    {
        var settings = OpenSettings();
        var services = new SystemServices();
        var main = new MainWindowViewModel(MainWindowViewModel.ReadVersion(), settings, services, platform, run => Dispatcher.UIThread.Post(run), http: (platform.Http ?? WebSender.CreateHttp)());
        settings.Failed += text => Dispatcher.UIThread.Post(() => main.Notify(text));
        settings.Changed += before =>
        {
            if (platform.Restart is { } restart && settings.Current.Language != before.Language)
            {
                Save();
                restart();
            }
        };
        if (ApplicationLifetime is IActivityApplicationLifetime activity)
        {
            activity.MainViewFactory = MakeView; // Android can discard the view and ask for a new one
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            single.MainView = MakeView();
        }

        if (this.TryGetFeature<IActivatableLifetime>() is { } activation)
        {
            activation.Activated += (_, e) =>
            {
                if (e is ProtocolActivatedEventArgs { Uri: var page })
                {
                    platform.SignInCallback?.Arrive(page);
                }
            };
            activation.Deactivated += (_, _) => Save();
        }

        await main.LoadAsync(ShippedMapData.Load, CancellationToken.None);

        void Save()
        {
            main.SaveViews();
            settings.Save();
            platform.KeepFiles?.Invoke();
        }

        Control MakeView()
        {
            var view = new MainView { DataContext = main };
            view.AttachedToVisualTree += (_, _) =>
            {
                services.Window = TopLevel.GetTopLevel(view);

                // The app's background extends behind the system bars and the camera. Avalonia keeps the view's contents out of that area.
                services.Window?.InsetsManager?.DisplayEdgeToEdgePreference = true;
            };
            return view;
        }
    }

    /// <summary>The parts of the settings that every window follows: theme, text size and density.</summary>
    public void ApplyLook(AppSettings settings) => (_look ??= new ThemeApplier(this)).Apply(settings);
}
