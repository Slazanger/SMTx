using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.App.Tests;
using SMTx.Core.Maps;
using SMTx.Map;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
[assembly: CollectionBehavior(DisableTestParallelization = true)] // the language of the texts is shared

namespace SMTx.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<SmtxApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>Remembers what was copied and opened.</summary>
internal sealed class FakeServices : ISystemServices
{
    public string? Copied { get; private set; }

    public Uri? Opened { get; private set; }

    public bool CanOpen { get; set; } = true;

    public bool CanCopy { get; set; } = true;

    public Task<bool> CopyAsync(string text)
    {
        Copied = text;
        return Task.FromResult(CanCopy);
    }

    public Task<bool> OpenAsync(Uri page)
    {
        Opened = page;
        return Task.FromResult(CanOpen);
    }
}

/// <summary>The app without a window, on the real map.</summary>
internal sealed class TestApp
{
    private static readonly MapGeometrySet Geometries = MapWorkspace.Prepare(ShippedMapData.Load(), new AppSettings(), NameLanguage.English);

    public TestApp(AppSettings? settings = null)
    {
        Strings.Culture = CultureInfo.GetCultureInfo("en");
        if (settings is not null)
        {
            Settings.Change(_ => settings);
        }

        Maps = new MapWorkspace(Geometries, Settings, Navigation);
        Shell = new ShellViewModel(Maps, Navigation, Settings, Services, Capabilities.None);
    }

    public static SystemId Jita { get; } = new(30000142);

    public SettingsService Settings { get; } = new(null, TimeProvider.System);

    public Navigation Navigation { get; } = new();

    public FakeServices Services { get; } = new();

    public MapWorkspace Maps { get; }

    public ShellViewModel Shell { get; }

    public T Panel<T>(string id)
        where T : PanelViewModel => (T)Shell.Panels.Find(id)!.Content;
}
