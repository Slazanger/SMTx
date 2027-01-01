namespace SMTx.App.Updates;

/// <summary>An available newer version.</summary>
public sealed record AppUpdate(string Version);

/// <summary>Finds, downloads and installs newer versions of the app, but only when asked. Call it from one place at a time.</summary>
public interface IUpdater
{
    /// <summary>Checks for the newest version. Null if this is already the newest.</summary>
    /// <param name="testVersions">Include test versions.</param>
    /// <exception cref="UpdateException">There was no answer, or not a valid one.</exception>
    Task<AppUpdate?> CheckAsync(bool testVersions, CancellationToken cancel);

    /// <summary>Downloads the version last found by <see cref="CheckAsync"/>, and checks that it is complete.</summary>
    /// <param name="progress">Called on any thread with 0 to 100.</param>
    /// <exception cref="UpdateException">The download failed.</exception>
    Task DownloadAsync(AppUpdate update, Action<int> progress, CancellationToken cancel);

    /// <summary>Installs the downloaded update as soon as this app has ended, which is up to the caller. This has to be the last thing the app does: Velopack 1.2.161 has been seen not to wait,
    /// and to end an app that was still running.</summary>
    /// <param name="restart">Start the new version afterwards.</param>
    /// <exception cref="UpdateException">It cannot be installed.</exception>
    void InstallAfterExit(AppUpdate update, bool restart);
}

/// <summary>An update failed. The message is shown to the player.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <param name="Check">Look for new versions automatically.</param>
/// <param name="TestVersions">Also offer test versions. Null until the player chooses: then they are only offered to players who already use one.</param>
/// <param name="Skipped">A version that the player does not want to hear about again.</param>
public sealed record UpdateSettings(bool Check = true, bool? TestVersions = null, string? Skipped = null);
