using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.About;

/// <summary>Which version this is, and how to report a problem.</summary>
public sealed partial class AboutViewModel : PanelViewModel
{
    public const string PanelId = "about";

    private static readonly Uri Home = new(PublicSite.Home), Issues = new(PublicSite.Issues), Discord = new(PublicSite.Discord);

    private readonly ISystemServices _services;
    private readonly Action? _showLog;

    /// <param name="showLog">Opens the log of the app. Null if there is none.</param>
    public AboutViewModel(string id, string version, ISystemServices services, Action? showLog = null)
        : base(id)
    {
        (_services, _showLog) = (services, showLog);
        Version = version;
    }

    public static PanelInfo Info(string version, ISystemServices services, Action? showLog = null) => new(PanelId, () => Strings.PanelAbout, Icons.About, id => new AboutViewModel(id, version, services, showLog));

    public string Version { get; }

    public string Title => $"{Strings.AppName} {Version}";

    public bool HasLog => _showLog is not null;

    public string Details => Describe(Version);

    /// <summary>What a report of a problem should say. Nothing in it is about the player.</summary>
    internal static string Describe(string version) => $"SMTx {version}\n{RuntimeInformation.OSDescription.Trim()} ({RuntimeInformation.RuntimeIdentifier})\n{RuntimeInformation.FrameworkDescription}\n{Strings.Culture.Name}";

    /// <summary>What came of the last click. Null if there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    [RelayCommand]
    private async Task CopyDetailsAsync() => Message = await _services.CopyAsync(Details) ? Strings.AboutCopied : Strings.Format(Strings.NotCopied, Details);

    [RelayCommand]
    private void ShowLog() => _showLog?.Invoke();

    [RelayCommand]
    private Task OpenHomeAsync() => OpenAsync(Home);

    [RelayCommand]
    private Task ReportAsync() => OpenAsync(Issues);

    [RelayCommand]
    private Task OpenDiscordAsync() => OpenAsync(Discord);

    private async Task OpenAsync(Uri page) => Message = await _services.OpenAsync(page) ? null : page.AbsoluteUri;
}
