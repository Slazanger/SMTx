using SMTx.App;
using SMTx.App.Updates;
using SMTx.Eve.Web;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace SMTx.Desktop;

/// <summary>Updates an installed app from the public releases on GitHub (decision 0013). Asks without a token and says nothing about the player.</summary>
/// <param name="source">Where to look, with versions for testing or without.</param>
/// <param name="arguments">What this copy was started with. The new version gets the same.</param>
internal sealed class VelopackUpdater(Func<bool, IUpdateSource> source, string[] arguments, IVelopackLocator? locator = null) : IUpdater
{
    private const string Repository = "https://github.com/Slazanger/SMTx";

    private (UpdateManager Manager, UpdateInfo Info)? _found;

    /// <summary>Null for a copy that was not installed, such as one that a developer just built. A portable one counts as installed.</summary>
    /// <param name="feed">A folder to look in, only in packages for trying updates. Null for GitHub.</param>
    public static VelopackUpdater? Find(string? feed, string version, string[] arguments, IVelopackLocator? locator = null)
    {
        IUpdateSource Source(bool testVersions) => feed is null ? GitHub(testVersions, new Downloader(version)) : new SimpleFileSource(new DirectoryInfo(feed));
        return new UpdateManager(Source(false), locator: locator).IsInstalled ? new(Source, arguments, locator) : null;
    }

    public static IUpdateSource GitHub(bool testVersions, IFileDownloader downloader) => new GithubSource(Repository, accessToken: null, testVersions, downloader);

    public async Task<AppUpdate?> CheckAsync(bool testVersions, CancellationToken cancel)
    {
        _found = null;
        var manager = new UpdateManager(source(testVersions), locator: locator);
        var info = await TryAsync(() => manager.CheckForUpdatesAsync().WaitAsync(cancel), cancel).ConfigureAwait(false);
        if (info is null)
        {
            return null;
        }

        _found = (manager, info);
        return new AppUpdate(info.TargetFullRelease.Version.ToString());
    }

    public Task DownloadAsync(AppUpdate update, Action<int> progress, CancellationToken cancel)
    {
        var (manager, info) = Find(update);
        return TryAsync(
            async () =>
            {
                await manager.DownloadUpdatesAsync(info, progress, cancel).ConfigureAwait(false);
                return true;
            },
            cancel);
    }

    public void InstallAfterExit(AppUpdate update, bool restart)
    {
        var (manager, info) = Find(update);
        try
        {
            manager.WaitExitThenApplyUpdates(info.TargetFullRelease, silent: !restart, restart, arguments);
        }
        catch (Exception error)
        {
            throw new UpdateException(error.Message, error);
        }
    }

    private (UpdateManager Manager, UpdateInfo Info) Find(AppUpdate update) =>
        _found is { } found && found.Info.TargetFullRelease.Version.ToString() == update.Version ? found : throw new UpdateException($"SMTx {update.Version} was not looked for.");

    // Velopack does not say what it can throw: anything from the network, the disk, a bad list or a damaged package.
    private static async Task<T> TryAsync<T>(Func<Task<T>> work, CancellationToken cancel)
    {
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (Exception error) when (!cancel.IsCancellationRequested)
        {
            throw new UpdateException(error.Message, error);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            throw new OperationCanceledException(error.Message, error, cancel);
        }
    }

    /// <summary>Fetches files under the name of this app instead of Velopack's.</summary>
    /// <param name="web">Stands in for the internet in tests.</param>
    internal sealed class Downloader(string version, HttpMessageHandler? web = null) : HttpClientFileDownloader
    {
        protected override HttpClient CreateHttpClient(IDictionary<string, string>? headers, double timeout)
        {
            var http = new HttpClient(web ?? CreateHttpClientHandler(), disposeHandler: web is null) { Timeout = TimeSpan.FromMinutes(timeout) };
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", WebSender.NameFor(version));
            foreach (var (name, value) in headers ?? new Dictionary<string, string>())
            {
                http.DefaultRequestHeaders.TryAddWithoutValidation(name, value);
            }

            return http;
        }
    }
}
