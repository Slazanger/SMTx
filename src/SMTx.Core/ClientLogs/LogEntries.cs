using SMTx.Core.Characters;
using SMTx.Core.Maps;

namespace SMTx.Core.ClientLogs;

/// <summary>An entry that one of the player's EVE clients wrote to its log files.</summary>
/// <param name="Listener">The character whose client wrote it.</param>
/// <param name="Id">Null in files from before EVE put IDs in their names.</param>
/// <param name="Time">
/// When it happened. For new lines this is when they arrived, because the player's clock can differ from EVE's. For old lines it is the
/// time in the line.
/// </param>
/// <param name="IsOld">Written before SMTx started following the file. Useful for showing the current situation, but never for an alert.</param>
public abstract record LogEntry(string Listener, CharacterId? Id, DateTimeOffset Time, bool IsOld);

/// <summary>A line in a chat channel. Every client in the channel logs it, so it can arrive more than once.</summary>
/// <param name="Written">The time in the line, which is the same in every client's log.</param>
public sealed record ChatLine(string Listener, CharacterId? Id, DateTimeOffset Time, bool IsOld, string Channel, string Sender, string Text, DateTimeOffset Written)
    : LogEntry(Listener, Id, Time, IsOld);

/// <summary>The character arrived in a system, or was already there when the client started.</summary>
/// <param name="System">Null for locations that are not on the map, such as wormholes.</param>
/// <param name="Name">The client's name for the location.</param>
public sealed record ArrivedLine(string Listener, CharacterId? Id, DateTimeOffset Time, bool IsOld, SystemId? System, string Name)
    : LogEntry(Listener, Id, Time, IsOld);

/// <summary>A line of the game log: combat, notifications and hints.</summary>
/// <param name="Kind">The word that EVE puts in brackets, such as "combat" or "notify".</param>
/// <param name="Text">Without markup.</param>
/// <param name="Incoming">Damage to this character. EVE shows it in red in every language.</param>
public sealed record GameLine(string Listener, CharacterId? Id, DateTimeOffset Time, bool IsOld, string Kind, string Text, bool Incoming)
    : LogEntry(Listener, Id, Time, IsOld);
