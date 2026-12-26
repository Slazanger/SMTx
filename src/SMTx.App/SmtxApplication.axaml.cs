using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using SMTx.App.Alerts;
using SMTx.App.Docking;
using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Overlay;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.Eve.Web;

namespace SMTx.App;

/// <param name="settingsFolder">Where to keep the player's settings. Null keeps nothing.</param>
/// <param name="platform">What this device can do.</param>
/// <param name="refusal">Why the app cannot run now, to show in place of everything else. Null if it can.</param>
public sealed partial class SmtxApplication(string? settingsFolder, Platform platform, Func<string>? refusal = null) : Application
{
    // For the previewer and for tests, which make their own windows.
    public SmtxApplication()
        : this(null, Platform.Nothing)
    {
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        DataTemplates.Add(DockingLayout.PanelTemplate);

        // Not in XAML: those templates keep a view for the next view model of the same type, with its texts in the old language.
        DataTemplates.Add(new FuncDataTemplate<ShellViewModel>((_, _) => new ShellView()));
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
            var settings = new SettingsService(settingsFolder, TimeProvider.System);
            ApplyLook(settings.Current);
            settings.Changed += _ => ApplyLook(settings.Current);

            var services = new SystemServices();
            var toasts = new ToastNotifier(() => services.Window as Window, TimeProvider.System);
            var main = new MainWindowViewModel(MainWindowViewModel.ReadVersion(), settings, services, platform, run => Dispatcher.UIThread.Post(run),
                toasts, () => services.Window?.TryGetPlatformHandle()?.Handle ?? 0, WebSender.CreateHttp(), platform.Overlays is { } overlays ? new OverlayWindows(overlays) : null);
            var window = new MainWindow(main, settings, platform.Tray);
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

            platform.OnlyCopy?.WhenCalled(() => Dispatcher.UIThread.Post(window.ComeBack));

            // A click on the app in the dock of a Mac.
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

            // Only once: a window that comes back from the tray opens again.
            async void Load(object? sender, EventArgs e)
            {
                window.Opened -= Load;
                Trace.TraceInformation($"Screens: {string.Join(", ", window.Screens.All.Select(screen => FormattableString.Invariant($"{screen.Bounds.Width}x{screen.Bounds.Height} at {screen.Scaling:0.##}")))}. Text size {FormattableString.Invariant($"{settings.Current.TextSize:0.##}")}.");
                await main.LoadAsync(ShippedMapData.Load, closing.Token);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The parts of the settings that every window follows: text size, and light or dark to match the map.</summary>
    public void ApplyLook(AppSettings settings)
    {
        Resources["ControlContentThemeFontSize"] = 14.0 * settings.TextSize;
        Resources["SmallFontSize"] = 12.0 * settings.TextSize;
        Resources["LargeFontSize"] = 20.0 * settings.TextSize;
        Resources["DockFontSizeNormal"] = 13.0 * settings.TextSize;
        RequestedThemeVariant = ColourSchemes.IsLight(ColourSchemes.Current(settings).Theme) ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}
