namespace SMTx.Core.Intel;

public enum IntelAge
{
    /// <summary>Just reported.</summary>
    Fresh,

    /// <summary>Probably still true.</summary>
    Stale,

    /// <summary>The hostiles have probably moved on.</summary>
    Historic,
}

/// <summary>How old a report can be for each age. The ages follow one another, and after the last one the report is no longer shown on the map.</summary>
public sealed record IntelAges(TimeSpan Fresh, TimeSpan Stale, TimeSpan Historic)
{
    /// <summary>SMT's defaults.</summary>
    public static IntelAges Default { get; } = new(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10));

    /// <summary>Null if the report is too old for the map.</summary>
    public IntelAge? Of(TimeSpan age) =>
        age < Fresh ? IntelAge.Fresh : age < Fresh + Stale ? IntelAge.Stale : age < Fresh + Stale + Historic ? IntelAge.Historic : null;
}
