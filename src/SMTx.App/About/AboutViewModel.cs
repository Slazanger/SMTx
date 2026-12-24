using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.About;

/// <summary>A part of the app and its licence.</summary>
public sealed class LicenceItem(string name, string licence, Func<string> text)
{
    public string Name => name;

    public string Licence => licence;

    /// <summary>Read when it is first shown, because some are long.</summary>
    public string Text => field ??= text();
}

/// <summary>Which version this is, how to report a problem, and the licences of everything in the app.</summary>
public sealed partial class AboutViewModel : PanelViewModel
{
    public const string PanelId = "about";

    private static readonly Uri Home = new("https://github.com/Slazanger/SMTx"), Issues = new("https://github.com/Slazanger/SMTx/issues/new/choose");

    private readonly ISystemServices _services;

    public AboutViewModel(string id, string version, ISystemServices services)
        : base(id)
    {
        _services = services;
        Version = version;
        var notices = new Notices(Read);
        Licences =
        [
            new(Strings.AppName, "MIT", () => Read("LICENSE").ReplaceLineEndings("\n")),
            .. notices.Components.Select(component => new LicenceItem(component.Name, component.Licence, () => notices.TextOf(component))),
        ];
        Licence = Licences[0];
    }

    public static PanelInfo Info(string version, ISystemServices services) => new(PanelId, () => Strings.PanelAbout, Icons.About, id => new AboutViewModel(id, version, services));

    public string Version { get; }

    public string Title => $"{Strings.AppName} {Version}";

    public IReadOnlyList<LicenceItem> Licences { get; }

    [ObservableProperty]
    public partial LicenceItem Licence { get; set; }

    /// <summary>What a report of a problem should say. Nothing in it is about the player.</summary>
    public string Details => $"SMTx {Version}\n{RuntimeInformation.OSDescription.Trim()} ({RuntimeInformation.RuntimeIdentifier})\n{RuntimeInformation.FrameworkDescription}\n{Strings.Culture.Name}";

    /// <summary>What came of the last click. Null if there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    [RelayCommand]
    private async Task CopyDetailsAsync() => Message = await _services.CopyAsync(Details) ? Strings.AboutCopied : Strings.NotCopied;

    [RelayCommand]
    private Task OpenHomeAsync() => OpenAsync(Home);

    [RelayCommand]
    private Task ReportAsync() => OpenAsync(Issues);

    private async Task OpenAsync(Uri page) => Message = await _services.OpenAsync(page) ? null : page.AbsoluteUri;

    /// <summary>A text from the "licences" folder, or the licence of the app itself. They are compiled in.</summary>
    internal static string Read(string name)
    {
        using var stream = typeof(AboutViewModel).Assembly.GetManifestResourceStream($"licences/{name}") ?? throw new FileNotFoundException($"The app was built without licences/{name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
