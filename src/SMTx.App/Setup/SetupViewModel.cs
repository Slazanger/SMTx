using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Sources;
using SMTx.Eve.ClientLogs;

namespace SMTx.App.Setup;

/// <summary>A chat channel that has a log.</summary>
/// <param name="IsRead">Its name contains one of the player's channel texts.</param>
/// <param name="Add">Starts reading this channel.</param>
public sealed record ChannelItem(string Name, string LastUsed, bool IsRead, IRelayCommand Add)
{
    public bool IsNotRead => !IsRead;
}

/// <summary>Finds EVE's logs, chooses channels, shows that messages are arriving, and deletes logs that are no longer needed.</summary>
public sealed partial class SetupViewModel : PanelViewModel
{
    public const string PanelId = "eve-logs";
    private const int MaxChannels = 30;

    private readonly LiveData _live;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly CancellationTokenSource _closing = new();
    private IReadOnlyList<LoggedChannel> _logged = [];
    private OldLogs? _old;
    private string? _shownFolder;

    public SetupViewModel(string id, LiveData live, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_live, _settings, _services) = (live, settings, services);
        _shownFolder = live.Folder;
        live.StatusChanged += OnStatusChanged;
        live.Heard += OnHeard;
        settings.Changed += OnSettingsChanged;
        OnDispose(() =>
        {
            live.StatusChanged -= OnStatusChanged;
            live.Heard -= OnHeard;
            settings.Changed -= OnSettingsChanged;
            _closing.Cancel();
        });
        _ = LoadChannelsCommand.ExecuteAsync(null);
    }

    public static PanelInfo Info(LiveData live, SettingsService settings, ISystemServices services) => new(
        PanelId, () => Strings.PanelSetup, Icons.Setup, id => new SetupViewModel(id, live, settings, services), Capabilities.ClientLogs);

    public string Status => SourcesViewModel.TextOf(_live.Status);

    /// <summary>What to do about the status, or when a client last wrote something.</summary>
    public string StatusDetail => _live.Status switch
    {
        { State: SourceState.Unavailable, Problem: { } problem } => problem,
        { State: SourceState.Off } => Strings.SetupNoFolder,
        { LastNews: { } last } => Strings.Format(Strings.LastWritten, last.ToLocalTime().ToString("g", Strings.Culture)),
        _ => Strings.SetupNoClient,
    };

    public string? Folder => _live.Folder;

    public bool IsOwnFolder => Logs.Folder is not null;

    /// <summary>Why the last chosen folder cannot be used.</summary>
    [ObservableProperty]
    public partial string? FolderProblem { get; private set; }

    [ObservableProperty]
    public partial ImmutableArray<ChannelItem> Channels { get; private set; } = [];

    /// <summary>One per line, like the other lists.</summary>
    public string ChannelTexts
    {
        get => TextLines.Join(Logs.ToFilters().Channels);
        set => Change(logs => logs with { Channels = TextLines.Split(value) }, TextLines.Split(value), Logs.ToFilters().Channels);
    }

    public string ClearWords
    {
        get => TextLines.Join(Logs.ToFilters().ClearWords);
        set => Change(logs => logs with { ClearWords = TextLines.Split(value) }, TextLines.Split(value), Logs.ToFilters().ClearWords);
    }

    public string Ignored
    {
        get => TextLines.Join(Logs.ToFilters().Ignored);
        set => Change(logs => logs with { Ignored = TextLines.Split(value) }, TextLines.Split(value), Logs.ToFilters().Ignored);
    }

    /// <summary>The last message from an intel channel, to confirm that they are arriving.</summary>
    public string Test => _live.LastHeard is { } heard
        ? Strings.Format(Strings.TestHeard, heard.Channel, heard.Time.ToLocalTime().ToString("g", Strings.Culture), heard.Sender, heard.Text)
        : Strings.TestWaiting;

    public bool HasHeard => _live.LastHeard is not null;

    /// <summary>In days.</summary>
    public IReadOnlyList<int> Ages { get; } = [1, 7, 30, 90];

    [ObservableProperty]
    public partial int Age { get; set; } = 30;

    /// <summary>Which old logs were found, and what happened to them.</summary>
    [ObservableProperty]
    public partial string? OldLogsText { get; private set; }

    /// <summary>The player is shown what would be deleted and can still cancel.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteOldLogsCommand))]
    public partial bool IsAsking { get; private set; }

    private LogSettings Logs => _settings.Current.Logs;

    [RelayCommand]
    private async Task ChooseFolder()
    {
        if (await _services.PickFolderAsync(Strings.ChooseFolder, Folder) is not { } chosen)
        {
            return;
        }

        string? meant = await Task.Run(() => LogFolders.FindLogsFolder(chosen));
        FolderProblem = meant is null ? Strings.Format(Strings.FolderWithoutLogs, chosen) : null;
        if (meant is not null)
        {
            _settings.Change(s => s with { Logs = Logs with { Folder = meant } });
        }
    }

    [RelayCommand]
    private void FindFolder()
    {
        FolderProblem = null;
        _settings.Change(s => s with { Logs = Logs with { Folder = null } });
    }

    [RelayCommand]
    private async Task LoadChannels()
    {
        try
        {
            _logged = await _live.ChannelsAsync(_closing.Token);
            ShowChannels();
        }
        catch (OperationCanceledException)
        {
            // The panel has been closed.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"The channels cannot be read: {error.Message}");
            FolderProblem = error.Message;
        }
    }

    [RelayCommand]
    private async Task FindOldLogs()
    {
        Forget();
        try
        {
            _old = await _live.FindOldLogsAsync(Age, CancellationToken.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Old logs: {error.Message}");
            OldLogsText = error.Message;
            return;
        }

        IsAsking = _old?.Files.Count > 0;
        OldLogsText = _old is { Files.Count: > 0 } old
            ? Strings.Format(Strings.OldLogsFound, old.Files.Count, (old.Bytes / 1e6).ToString("0.#", CultureInfo.CurrentCulture), old.Before.ToLocalTime().ToString("d", Strings.Culture), old.Folder)
            : Strings.OldLogsNone;
    }

    [RelayCommand(CanExecute = nameof(IsAsking))]
    private async Task DeleteOldLogs()
    {
        // Delete exactly what the player was shown, even if the folder or age has changed since.
        if (_old is not { } old)
        {
            return;
        }

        Forget();
        var (deleted, problem) = await Task.Run(() => old.Delete(CancellationToken.None));
        OldLogsText = Strings.Format(Strings.OldLogsDeleted, deleted) + (problem is null ? "" : $"\n{Strings.Format(Strings.OldLogsKept, problem)}");
        await LoadChannels();
    }

    [RelayCommand]
    private void KeepOldLogs() => Forget();

    partial void OnAgeChanged(int value) => Forget();

    private void Forget() => (_old, IsAsking, OldLogsText) = (null, false, null);

    private void ShowChannels()
    {
        var filters = Logs.ToFilters();
        Channels =
        [
            .. _logged.Take(MaxChannels).Select(channel => new ChannelItem(
                channel.Name, channel.LastStarted.ToLocalTime().ToString("d", Strings.Culture), filters.WantsChannel(channel.Name),
                new RelayCommand(() => ChannelTexts = $"{ChannelTexts}\n{channel.Name}"))),
        ];
    }

    private void Change(Func<LogSettings, LogSettings> change, IReadOnlyList<string> now, IReadOnlyList<string> before)
    {
        if (!now.SequenceEqual(before))
        {
            _settings.Change(s => s with { Logs = change(Logs) });
        }
    }

    private void OnStatusChanged()
    {
        bool moved = _shownFolder != Folder;
        _shownFolder = Folder;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusDetail));
        OnPropertyChanged(nameof(Folder));
        if (moved)
        {
            Forget();
            _ = LoadChannelsCommand.ExecuteAsync(null);
        }
    }

    private void OnHeard()
    {
        OnPropertyChanged(nameof(Test));
        OnPropertyChanged(nameof(HasHeard));
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (before.Logs != _settings.Current.Logs)
        {
            OnPropertyChanged(nameof(ChannelTexts));
            OnPropertyChanged(nameof(ClearWords));
            OnPropertyChanged(nameof(Ignored));
            OnPropertyChanged(nameof(IsOwnFolder));
            ShowChannels();
        }
    }
}
