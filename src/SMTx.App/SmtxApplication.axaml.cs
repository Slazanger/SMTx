using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using SMTx.App.Docking;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.Shell;

namespace SMTx.App;

/// <param name="settingsFolder">Where to keep the player's settings. Null keeps nothing.</param>
/// <param name="device">What this device can do.</param>
public sealed partial class SmtxApplication(string? settingsFolder, Capabilities device) : Application
{
    // For the previewer and for tests, which make their own windows.
    public SmtxApplication()
        : this(null, Capabilities.None)
    {
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        DataTemplates.Add(DockingLayout.PanelTemplate);

        // Not in XAML: those templates keep a view for the next view model of the same type, with its texts in the old language.
        DataTemplates.Add(new FuncDataTemplate<ShellViewModel>((_, _) => new ShellView()));
        ApplyLook(new AppSettings());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = new SettingsService(settingsFolder, TimeProvider.System);
            ApplyLook(settings.Current);
            settings.Changed += _ => ApplyLook(settings.Current);

            var services = new SystemServices();
            var main = new MainWindowViewModel(MainWindowViewModel.ReadVersion(), settings, services, device);
            var window = new MainWindow(main, settings);
            services.Window = window;
            var closing = new CancellationTokenSource();
            desktop.Exit += (_, _) =>
            {
                closing.Cancel();
                settings.Dispose();
            };
            desktop.MainWindow = window;
            window.Opened += async (_, _) => await main.LoadAsync(ShippedMapData.Load, closing.Token);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The parts of the settings that every window follows: text size, and light or dark to match the map.</summary>
    public void ApplyLook(AppSettings settings)
    {
        Resources["ControlContentThemeFontSize"] = 14.0 * settings.TextSize;
        Resources["LargeFontSize"] = 20.0 * settings.TextSize;
        Resources["DockFontSizeNormal"] = 13.0 * settings.TextSize;
        RequestedThemeVariant = ColourSchemes.IsLight(ColourSchemes.Current(settings).Theme) ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}
