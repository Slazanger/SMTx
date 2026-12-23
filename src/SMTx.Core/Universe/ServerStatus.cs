namespace SMTx.Core.Universe;

/// <param name="IsVip">Only CCP's own staff can log in, as right after downtime.</param>
public sealed record ServerStatus(int Players, string Version, DateTimeOffset Start, bool IsVip);
