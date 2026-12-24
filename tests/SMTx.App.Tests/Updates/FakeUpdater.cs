using SMTx.App.Updates;

namespace SMTx.App.Tests.Updates;

/// <summary>Finds and fetches what a test says.</summary>
internal sealed class FakeUpdater : IUpdater
{
    /// <summary>The newest version, or null if the app is.</summary>
    public string? Newest { get; set; }

    /// <summary>What goes wrong with everything that is asked.</summary>
    public string? Problem { get; set; }

    /// <summary>Whether versions for testing were asked for, each time.</summary>
    public List<bool> Checks { get; } = [];

    /// <summary>A download waits for this.</summary>
    public TaskCompletionSource Arrived { get; } = new();

    public Action<int>? Progress { get; private set; }

    public (string Version, bool Restart)? Installed { get; private set; }

    /// <summary>Called at the moment of installing.</summary>
    public Action? Installing { get; set; }

    public Task<AppUpdate?> CheckAsync(bool testVersions, CancellationToken cancel)
    {
        Checks.Add(testVersions);
        return Problem is null ? Task.FromResult(Newest is null ? null : new AppUpdate(Newest)) : Task.FromException<AppUpdate?>(new UpdateException(Problem));
    }

    public async Task DownloadAsync(AppUpdate update, Action<int> progress, CancellationToken cancel)
    {
        Progress = progress;
        await Arrived.Task.WaitAsync(cancel);
        if (Problem is not null)
        {
            throw new UpdateException(Problem);
        }
    }

    public void InstallAfterExit(AppUpdate update, bool restart)
    {
        Installing?.Invoke();
        Installed = Problem is null ? (update.Version, restart) : throw new UpdateException(Problem);
    }
}
