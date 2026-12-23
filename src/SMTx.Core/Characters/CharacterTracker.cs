using System.Collections.Immutable;
using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;

namespace SMTx.Core.Characters;

/// <summary>One of the player's characters, as far as the logs tell.</summary>
/// <param name="System">Null while it is not known, or not on the map.</param>
/// <param name="Place">What the client calls the place, which can be a wormhole.</param>
/// <param name="Since">When they arrived there.</param>
/// <param name="LastSeen">When their client last wrote something.</param>
public sealed record Character(string Name, CharacterId? Id, SystemId? System, string? Place, DateTimeOffset? Since, DateTimeOffset LastSeen, bool IsOnline);

/// <summary>Knows where the player's characters are. Not safe for several threads; the lists it gives out are.</summary>
public sealed class CharacterTracker
{
    /// <summary>Without a list of windows, a client that wrote nothing for this long has probably been closed.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromHours(1);

    /// <summary>A client that wrote something this recently is running, whatever its window is called.</summary>
    public static readonly TimeSpan Recent = TimeSpan.FromMinutes(2);

    /// <summary>In the order in which they were first seen.</summary>
    public ImmutableArray<Character> All { get; private set; } = [];

    public Character? Find(string? name) => All.FirstOrDefault(character => character.Name == name);

    /// <summary>Their client wrote something.</summary>
    public void Seen(string name, CharacterId? id, DateTimeOffset time) => Change(name, id, time, character => character);

    /// <summary>They arrived somewhere. Returns true if that is somewhere else than before.</summary>
    public bool Arrived(ArrivedLine line)
    {
        bool moved = false;
        Change(line.Listener, line.Id, line.Time, character =>
        {
            if (line.Time < character.Since || (character.Place == line.Name && character.System == line.System))
            {
                return character;
            }

            moved = true;
            return character with { System = line.System, Place = line.Name, Since = line.Time };
        });
        return moved;
    }

    /// <summary>Works out who is online. Call it now and then, because nothing is written when a client closes.</summary>
    /// <param name="windows">The characters that have an open EVE window. Null if that cannot be known here, and then the logs have to do.</param>
    public void Refresh(DateTimeOffset now, IReadOnlySet<string>? windows)
    {
        var refreshed = All.Select(character =>
        {
            bool online = now - character.LastSeen < (windows is null ? Quiet : Recent) || windows?.Contains(character.Name) == true;
            return online == character.IsOnline ? character : character with { IsOnline = online };
        }).ToImmutableArray();
        if (!refreshed.SequenceEqual(All))
        {
            All = refreshed;
        }
    }

    public void Clear() => All = [];

    private void Change(string name, CharacterId? id, DateTimeOffset time, Func<Character, Character> change)
    {
        if (name.Length == 0)
        {
            return;
        }

        int at = All.IndexOf(Find(name)!);
        var before = at >= 0 ? All[at] : new Character(name, id, null, null, null, time, false);
        var after = change(before with { Id = before.Id ?? id, LastSeen = time > before.LastSeen ? time : before.LastSeen });
        All = at >= 0 ? All.SetItem(at, after) : All.Add(after);
    }
}
