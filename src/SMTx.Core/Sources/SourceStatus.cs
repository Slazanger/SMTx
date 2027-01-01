namespace SMTx.Core.Sources;

public enum SourceState
{
    /// <summary>The player has not set up the source, or has turned it off.</summary>
    Off,

    /// <summary>The source works, and new data will arrive.</summary>
    Live,

    /// <summary>The source works, but it has sent nothing for so long that its data is out of date.</summary>
    Stale,

    /// <summary>The source does not work. The problem says why.</summary>
    Unavailable,
}

/// <summary>The state of a data source. The player has to see this: a quiet map must never look like a broken one.</summary>
/// <param name="LastNews">When the source last sent something. Null if it has not sent anything yet.</param>
/// <param name="Problem">In the words of the operating system or the server.</param>
public sealed record SourceStatus(SourceState State, DateTimeOffset? LastNews = null, string? Problem = null);
