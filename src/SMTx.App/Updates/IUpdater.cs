namespace SMTx.App.Updates;

/// <summary>A newer version that can be had.</summary>
public sealed record AppUpdate(string Version);

/// <summary>Finds, fetches and installs newer versions of the app. Nothing of it happens unless it is asked for. Call it from one place at a time.</summary>
public interface IUpdater
{
    /// <summary>Asks for the newest version. Null if this is it.</summary>
    /// <param name="testVersions">Versions for testing count too.</param>
    /// <exception cref="UpdateException">There was no answer, or not a good one.</exception>
    Task<AppUpdate?> CheckAsync(bool testVersions, CancellationToken cancel);

    /// <summary>Fetches the version that <see cref="CheckAsync"/> found last, and checks that it arrived whole.</summary>
    /// <param name="progress">Called on any thread with 0 to 100.</param>
    /// <exception cref="UpdateException">It did not arrive.</exception>
    Task DownloadAsync(AppUpdate update, Action<int> progress, CancellationToken cancel);

    /// <summary>Installs what was fetched as soon as this app has ended, which is up to the caller. It has to be the last thing the app does: Velopack 1.2.161 was seen not to wait,
    /// and to end an app that still ran.</summary>
    /// <param name="restart">Start the new version then.</param>
    /// <exception cref="UpdateException">It cannot be installed.</exception>
    void InstallAfterExit(AppUpdate update, bool restart);
}

/// <summary>Something about an update went wrong. The message is shown to the player.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <param name="Check">Look for new versions without being asked.</param>
/// <param name="TestVersions">Also offer versions for testing. Null as long as the player has not chosen: then only to those who use one already.</param>
/// <param name="Skipped">A version that the player does not want to hear of again.</param>
public sealed record UpdateSettings(bool Check = true, bool? TestVersions = null, string? Skipped = null);
