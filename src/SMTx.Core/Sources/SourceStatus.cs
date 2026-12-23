namespace SMTx.Core.Sources;

public enum SourceState
{
    /// <summary>The player has not set it up, or turned it off.</summary>
    Off,

    /// <summary>It works, and new data will arrive.</summary>
    Live,

    /// <summary>It works, but nothing has come from it for so long that what it said is out of date.</summary>
    Stale,

    /// <summary>It does not work. The problem says why.</summary>
    Unavailable,
}

/// <summary>How a source of data is doing. The player has to see this: a quiet map must never look like a broken one.</summary>
/// <param name="LastNews">When something last came from it. Null if nothing has yet.</param>
/// <param name="Problem">In the words of the operating system or the server.</param>
public sealed record SourceStatus(SourceState State, DateTimeOffset? LastNews = null, string? Problem = null);
