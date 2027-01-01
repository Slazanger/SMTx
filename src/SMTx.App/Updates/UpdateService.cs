using System.Diagnostics;
using SMTx.App.Settings;

namespace SMTx.App.Updates;

public enum UpdateState
{
    /// <summary>Not checked yet.</summary>
    Unknown,
    Checking,

    /// <summary>There is no newer version.</summary>
    Newest,

    /// <summary>There is a newer version.</summary>
    Available,
    Downloading,

    /// <summary>The update has been downloaded and can be installed.</summary>
    Ready,

    /// <summary>The update will be installed when the app ends.</summary>
    Waiting,
    Failed,
}

/// <summary>Checks for new versions at the start and once a day. Everything else only happens when the player asks for it. Use it on the UI thread.</summary>
public sealed class UpdateService : IDisposable
{
    internal static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private readonly IUpdater? _updater;
    private readonly SettingsService _settings;
    private readonly Action<Action> _onUiThread;
    private readonly ITimer _timer;
    private readonly CancellationTokenSource _closing = new();
    private CancellationTokenSource? _download;
    private AppUpdate? _update;
    private bool _installAtEnd, _restart, _isDisposed;

    /// <param name="updater">Null if this copy cannot update itself.</param>
    /// <param name="version">The version of the running app.</param>
    public UpdateService(IUpdater? updater, string version, SettingsService settings, TimeProvider time, Action<Action> onUiThread)
    {
        (_updater, Version, _settings, _onUiThread) = (updater, version, settings, onUiThread);
        _timer = time.CreateTimer(_ => onUiThread(CheckByItself), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public event Action? Changed;

    /// <summary>The app should quit now, because the player wants the new version immediately.</summary>
    public event Action? QuitRequested;

    public string Version { get; }

    public bool CanUpdate => _updater is not null;

    public UpdateState State { get; private set; }

    /// <summary>The download progress, from 0 to 100.</summary>
    public int Progress { get; private set; }

    /// <summary>What went wrong, if anything did.</summary>
    public string? Problem { get; private set; }

    /// <summary>The newer version, if there is one.</summary>
    public string? NewVersion => _update?.Version;

    /// <summary>The player should be told about the new version now.</summary>
    public bool IsOffered { get; private set; }

    public bool ChecksByItself
    {
        get => Choices.Check;
        set
        {
            _settings.Change(s => s with { Updates = Choices with { Check = value } });
            if (value && State == UpdateState.Unknown)
            {
                CheckByItself();
            }
        }
    }

    public bool TestVersions
    {
        // A test version has a "-" in its number, such as 1.0.0-beta.1.
        get => Choices.TestVersions ?? Version.Contains('-', StringComparison.Ordinal);
        set => _settings.Change(s => s with { Updates = Choices with { TestVersions = value } });
    }

    private UpdateSettings Choices => _settings.Current.Updates;

    /// <summary>Starts checking regularly.</summary>
    public void Start()
    {
        if (CanUpdate && !_isDisposed)
        {
            _timer.Change(Interval, Interval);
            CheckByItself();
        }
    }

    /// <summary>Checks because the player asked. Also offers a version that was skipped.</summary>
    public Task CheckAsync() => CheckAsync(isAsked: true);

    public async Task DownloadAsync()
    {
        if (_updater is null || _update is not { } update || State is not (UpdateState.Available or UpdateState.Failed))
        {
            return;
        }

        using var download = _download = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        try
        {
            Progress = 0;
            Go(UpdateState.Downloading);
            await _updater.DownloadAsync(update, percent => _onUiThread(() => ShowProgress(percent)), download.Token);
            Go(UpdateState.Ready);
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            Go(UpdateState.Available);
        }
        catch (UpdateException error)
        {
            Fail(error);
        }
        finally
        {
            _download = null;
        }
    }

    public void CancelDownload() => _download?.Cancel();

    /// <param name="now">Quit the app now and start the new version. Otherwise it is installed when the player next quits.</param>
    public void Install(bool now)
    {
        if (_updater is null || _update is null || State != UpdateState.Ready)
        {
            return;
        }

        (_installAtEnd, _restart, IsOffered) = (true, now, now);
        Go(UpdateState.Waiting);
        if (now)
        {
            QuitRequested?.Invoke();
        }
    }

    /// <summary>Does not mention the update again until the next start.</summary>
    public void Later()
    {
        IsOffered = false;
        Changed?.Invoke();
    }

    /// <summary>Never mentions this version again.</summary>
    public void Skip()
    {
        _settings.Change(s => s with { Updates = Choices with { Skipped = NewVersion } });
        Later();
    }

    /// <summary>Starts the installation, if the player wanted one. Call it when everything else has ended:
    /// the installer may not wait for this app, and ends it if it is still running.</summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _timer.Dispose();
        _closing.Cancel();
        if (_installAtEnd && _update is { } update)
        {
            _settings.Save();
            try
            {
                _updater!.InstallAfterExit(update, _restart);
            }
            catch (UpdateException error)
            {
                Trace.TraceWarning($"The update was not installed: {error.Message}"); // it will be offered again at the next start
            }
        }
    }

    private async void CheckByItself()
    {
        if (Choices.Check && !_isDisposed)
        {
            await CheckAsync(isAsked: false);
        }
    }

    private async Task CheckAsync(bool isAsked)
    {
        // Not while something is in progress, and not when an update has already been downloaded.
        if (_updater is null || State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Ready or UpdateState.Waiting)
        {
            return;
        }

        try
        {
            Go(UpdateState.Checking);
            var before = _update;
            _update = await _updater.CheckAsync(TestVersions, _closing.Token);

            // The daily check finds the same version again. That is not news to somebody who chose "Later".
            bool isNews = isAsked || _update != before;
            IsOffered = _update is not null && (isNews ? isAsked || _update.Version != Choices.Skipped : IsOffered);
            Go(_update is null ? UpdateState.Newest : UpdateState.Available);
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
        }
        catch (UpdateException error)
        {
            (_update, IsOffered) = (null, false);
            Fail(error);
        }
    }

    private void ShowProgress(int percent)
    {
        if (State == UpdateState.Downloading && percent != Progress)
        {
            Progress = percent;
            Changed?.Invoke();
        }
    }

    private void Fail(UpdateException error)
    {
        Trace.TraceWarning($"Update: {error.Message}");
        Go(UpdateState.Failed, error.Message);
    }

    private void Go(UpdateState state, string? problem = null)
    {
        if (!_isDisposed)
        {
            (State, Problem) = (state, problem);
            Changed?.Invoke();
        }
    }
}
