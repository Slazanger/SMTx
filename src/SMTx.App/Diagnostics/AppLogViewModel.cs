using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.About;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Diagnostics;

/// <param name="Side">The time, severity and number of repeats.</param>
public sealed record AppLogItem(string Side, string Text, bool IsProblem);

/// <summary>The app's own log, newest first, and the ways to share it.</summary>
public sealed partial class AppLogViewModel : PanelViewModel
{
    public const string PanelId = "app-log";

    /// <summary>GitHub accepts 65,536 characters for a whole report.</summary>
    private const int MostCopied = 40_000;

    private static readonly Uri Issues = new(PublicSite.Issues);

    private readonly AppLog _log;
    private readonly LiveData _live;
    private readonly ISystemServices _services;
    private readonly string _details;
    private long _seen = -1;

    public AppLogViewModel(string id, AppLog log, LiveData live, string version, ISystemServices services)
        : base(id)
    {
        (_log, _live, _services, _details) = (log, live, services, AboutViewModel.Describe(version));
        live.Ticked += Look;
        OnDispose(() => live.Ticked -= Look);
        Refresh();
    }

    public static PanelInfo Info(AppLog log, LiveData live, string version, ISystemServices services) =>
        new(PanelId, () => Strings.PanelAppLog, Icons.AppLog, id => new AppLogViewModel(id, log, live, version, services));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<AppLogItem> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    [ObservableProperty]
    public partial bool OnlyProblems { get; set; }

    /// <summary>Why there is no file. Null if there is one.</summary>
    public string? Problem => _log.Problem is { } problem ? Strings.Format(Strings.AppLogNotKept, problem) : null;

    /// <summary>The result of the last click. Null if there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    protected override void OnShown() => Look();

    partial void OnOnlyProblemsChanged(bool value) => Refresh();

    /// <summary>Copies the log as a code block, which GitHub and Discord show unchanged.</summary>
    [RelayCommand]
    private async Task CopyAsync() => Message = await _services.CopyAsync($"```\n{_details}\n\n{_log.Tail(MostCopied).TrimEnd()}\n```") ? Strings.AboutCopied : Strings.Format(Strings.NotCopied, _log.Folder);

    [RelayCommand]
    private async Task OpenFolderAsync() => Message = _log.Folder is { } folder && !await _services.OpenFolderAsync(folder) ? folder : null;

    [RelayCommand]
    private async Task ReportAsync() => Message = await _services.OpenAsync(Issues) ? null : Issues.AbsoluteUri;

    /// <summary>Runs at most once a second: the log can be written to from any thread, and often.</summary>
    private void Look()
    {
        if (IsShown && _log.Changes != _seen)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        _seen = _log.Changes;
        Items =
        [
            .. _log.Entries.Reverse().Where(entry => !OnlyProblems || entry.Level != LogLevel.Information).Select(entry => new AppLogItem(
                string.Join(" · ", new[] { entry.Time.ToLocalTime().ToString("T", Strings.Culture), NameOf(entry.Level), entry.Times > 1 ? $"× {entry.Times.ToString("N0", Strings.Culture)}" : null }.OfType<string>()),
                entry.Text, entry.Level != LogLevel.Information)),
        ];
        OnPropertyChanged(nameof(Problem));
    }

    private static string? NameOf(LogLevel level) => level switch
    {
        LogLevel.Error => Strings.AppLogError,
        LogLevel.Warning => Strings.AppLogWarning,
        _ => null,
    };
}
