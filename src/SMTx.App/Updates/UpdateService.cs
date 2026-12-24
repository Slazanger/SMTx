using System.Diagnostics;
using SMTx.App.Settings;

namespace SMTx.App.Updates;

public enum UpdateState
{
    /// <summary>Not looked yet.</summary>
    Unknown,
    Checking,

    /// <summary>There is nothing newer.</summary>
    Newest,

    /// <summary>There is something newer.</summary>
    Available,
    Downloading,

    /// <summary>It is here and can be installed.</summary>
    Ready,

    /// <summary>It will be installed when the app ends.</summary>
    Waiting,
    Failed,
}

/// <summary>Looks for new versions at the start and once a day, and does the rest only when the player says so. Use it on the UI thread.</summary>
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
    private bool _installAtEnd, _isDisposed;

    /// <param name="updater">Null if this copy cannot update itself.</param>
    /// <param name="version">Of the running app.</param>
    public UpdateService(IUpdater? updater, string version, SettingsService settings, TimeProvider time, Action<Action> onUiThread)
    {
        (_updater, Version, _settings, _onUiThread) = (updater, version, settings, onUiThread);
        _timer = time.CreateTimer(_ => onUiThread(CheckByItself), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public event Action? Changed;

    /// <summary>The app should end now, because the player wants the new version at once.</summary>
    public event Action? QuitRequested;

    public string Version { get; }

    public bool CanUpdate => _updater is not null;

    public UpdateState State { get; private set; }

    /// <summary>From 0 to 100, while it arrives.</summary>
    public int Progress { get; private set; }

    /// <summary>What went wrong, if anything did.</summary>
    public string? Problem { get; private set; }

    /// <summary>The newer version, if there is one.</summary>
    public string? NewVersion => _update?.Version;

    /// <summary>The player should hear of the new version now.</summary>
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
        // A version for testing has a "-" in its number, such as 1.0.0-beta.1.
        get => Choices.TestVersions ?? Version.Contains('-', StringComparison.Ordinal);
        set => _settings.Change(s => s with { Updates = Choices with { TestVersions = value } });
    }

    private UpdateSettings Choices => _settings.Current.Updates ?? new();

    /// <summary>Starts to look now and then.</summary>
    public void Start()
    {
        if (CanUpdate && !_isDisposed)
        {
            _timer.Change(Interval, Interval);
            CheckByItself();
        }
    }

    /// <summary>Looks because the player asked. Offers a version that was skipped, too.</summary>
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

    /// <param name="now">End the app now and start the new version. Otherwise it is installed whenever the player quits.</param>
    public void Install(bool now)
    {
        if (_updater is null || _update is not { } update || State != UpdateState.Ready)
        {
            return;
        }

        try
        {
            if (now)
            {
                // Waits until this app has ended, so that the settings are saved first.
                _updater.InstallAfterExit(update, restart: true);
            }

            IsOffered = now;
            Go(UpdateState.Waiting);
        }
        catch (UpdateException error)
        {
            Fail(error);
            return;
        }

        if (now)
        {
            QuitRequested?.Invoke();
        }
        else
        {
            _installAtEnd = true;
        }
    }

    /// <summary>Says no more about it until the next start.</summary>
    public void Later()
    {
        IsOffered = false;
        Changed?.Invoke();
    }

    /// <summary>Says no more about this version, ever.</summary>
    public void Skip()
    {
        _settings.Change(s => s with { Updates = Choices with { Skipped = NewVersion } });
        Later();
    }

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
            try
            {
                _updater!.InstallAfterExit(update, restart: false);
            }
            catch (UpdateException error)
            {
                Trace.TraceWarning($"The update was not installed: {error.Message}"); // it is offered again at the next start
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
        // Not in the middle of something, and not when an update is here already.
        if (_updater is null || State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Ready or UpdateState.Waiting)
        {
            return;
        }

        try
        {
            Go(UpdateState.Checking);
            var before = _update;
            _update = await _updater.CheckAsync(TestVersions, _closing.Token);

            // Once a day it finds the same one again. That is no news to somebody who said "Later".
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
