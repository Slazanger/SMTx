namespace SMTx.Core.Intel;

public enum IntelAge
{
    /// <summary>Just reported.</summary>
    Fresh,

    /// <summary>Probably still true.</summary>
    Stale,

    /// <summary>They have probably moved on.</summary>
    Historic,
}

/// <summary>How long a report counts as each age. One follows the other, and after the last it is no longer shown on the map.</summary>
public sealed record IntelAges(TimeSpan Fresh, TimeSpan Stale, TimeSpan Historic)
{
    /// <summary>What SMT starts with.</summary>
    public static IntelAges Default { get; } = new(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10));

    /// <summary>Null if it is too old for the map.</summary>
    public IntelAge? Of(TimeSpan age) =>
        age < Fresh ? IntelAge.Fresh : age < Fresh + Stale ? IntelAge.Stale : age < Fresh + Stale + Historic ? IntelAge.Historic : null;
}
