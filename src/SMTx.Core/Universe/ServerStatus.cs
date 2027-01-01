namespace SMTx.Core.Universe;

/// <param name="IsVip">Only CCP staff can log in, as happens right after downtime.</param>
public sealed record ServerStatus(int Players, string Version, DateTimeOffset Start, bool IsVip);
