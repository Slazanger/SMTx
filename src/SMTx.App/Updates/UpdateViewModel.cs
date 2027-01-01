using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.About;
using SMTx.App.Resources;

namespace SMTx.App.Updates;

/// <summary>The update as the player sees it: a bar under the menu, and a section in the options.</summary>
public sealed partial class UpdateViewModel : ObservableObject, IDisposable
{
    private readonly UpdateService _updates;
    private readonly ISystemServices _services;

    public UpdateViewModel(UpdateService updates, ISystemServices services)
    {
        (_updates, _services) = (updates, services);
        updates.Changed += Refresh;
    }

    public bool CanUpdate => _updates.CanUpdate;

    /// <summary>Whether the bar is shown.</summary>
    public bool IsOffered => _updates.IsOffered;

    public bool ChecksByItself
    {
        get => _updates.ChecksByItself;
        set => _updates.ChecksByItself = value;
    }

    public bool TestVersions
    {
        get => _updates.TestVersions;
        set => _updates.TestVersions = value;
    }

    public string Text => _updates.State switch
    {
        _ when !CanUpdate => Strings.UpdateNotHere,
        UpdateState.Checking => Strings.UpdateChecking,
        UpdateState.Newest => Strings.Format(Strings.UpdateNewest, _updates.Version),
        UpdateState.Available => Strings.Format(Strings.UpdateAvailable, _updates.NewVersion, _updates.Version),
        UpdateState.Downloading => Strings.Format(Strings.UpdateDownloading, _updates.NewVersion, _updates.Progress),
        UpdateState.Ready => Strings.Format(Strings.UpdateReady, _updates.NewVersion),
        UpdateState.Waiting => Strings.Format(Strings.UpdateWaiting, _updates.NewVersion),
        UpdateState.Failed => Strings.Format(Strings.UpdateFailed, _updates.Problem),
        _ => Strings.Format(Strings.UpdateUnknown, _updates.Version),
    };

    public bool HasNews => _updates.NewVersion is not null;

    /// <summary>The update can be downloaded, or downloaded again after a failure.</summary>
    public bool CanDownload => HasNews && _updates.State is (UpdateState.Available or UpdateState.Failed);

    public bool IsDownloading => _updates.State == UpdateState.Downloading;

    public bool IsReady => _updates.State == UpdateState.Ready;

    public bool CanCheck => CanUpdate && _updates.State is (UpdateState.Unknown or UpdateState.Newest or UpdateState.Available or UpdateState.Failed);

    public void Dispose() => _updates.Changed -= Refresh;

    [RelayCommand]
    private Task CheckAsync() => _updates.CheckAsync();

    [RelayCommand]
    private Task DownloadAsync() => _updates.DownloadAsync();

    [RelayCommand]
    private void Cancel() => _updates.CancelDownload();

    [RelayCommand]
    private void InstallNow() => _updates.Install(now: true);

    [RelayCommand]
    private void InstallAtEnd() => _updates.Install(now: false);

    [RelayCommand]
    private void Later() => _updates.Later();

    [RelayCommand]
    private void Skip() => _updates.Skip();

    /// <summary>Opens the release notes of the new version, or the list of all versions if there is no newer one.</summary>
    [RelayCommand]
    private Task OpenPageAsync() => _services.OpenAsync(new Uri(_updates.NewVersion is { } version ? $"{PublicSite.Releases}/tag/v{version}" : PublicSite.Releases));

    private void Refresh() => OnPropertyChanged(""); // all properties
}
