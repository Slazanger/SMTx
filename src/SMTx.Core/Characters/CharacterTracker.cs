using System.Collections.Immutable;
using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;

namespace SMTx.Core.Characters;

/// <summary>One of the player's characters, as far as is known from the logs and ESI.</summary>
/// <param name="System">Null while it is unknown or not on the map.</param>
/// <param name="Place">The client's name for the location, which can be a wormhole.</param>
/// <param name="Since">When they arrived there.</param>
/// <param name="LastSeen">When their client last wrote something.</param>
/// <param name="IsSignedIn">ESI may be asked about them.</param>
public sealed record Character(string Name, CharacterId? Id, SystemId? System, string? Place, DateTimeOffset? Since, DateTimeOffset LastSeen, bool IsOnline, bool IsSignedIn = false);

/// <summary>Tracks where the player's characters are. Not thread-safe, but the lists it returns are.</summary>
public sealed class CharacterTracker
{
    /// <summary>If the open windows are not known, a client that has written nothing for this long has probably been closed.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromHours(1);

    /// <summary>A client that wrote something this recently is running, whatever the title of its window.</summary>
    public static readonly TimeSpan Recent = TimeSpan.FromMinutes(2);

    /// <summary>How far the logs are ahead of ESI after a jump.</summary>
    public static readonly TimeSpan Ahead = TimeSpan.FromSeconds(10);

    /// <summary>ESI reports every minute whether a character is online. After this long, a report no longer counts.</summary>
    public static readonly TimeSpan PresenceHolds = TimeSpan.FromMinutes(3);

    private readonly Dictionary<CharacterId, (bool IsOnline, DateTimeOffset Time)> _presence = [];

    /// <summary>Characters whose latest location came from ESI, so the logs are not ahead of it.</summary>
    private readonly HashSet<string> _byEsi = [];

    /// <summary>In the order in which they were first seen.</summary>
    public ImmutableArray<Character> All { get; private set; } = [];

    public Character? Find(string? name) => All.FirstOrDefault(character => character.Name == name);

    /// <summary>Called when a character's client wrote something.</summary>
    public void Seen(string name, CharacterId? id, DateTimeOffset time) => Change(name, id, time, character => character);

    /// <summary>Called when a character arrived somewhere. Returns true if their location changed.</summary>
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
            _byEsi.Remove(character.Name);
            return character with { System = line.System, Place = line.Name, Since = line.Time };
        });
        return moved;
    }

    /// <summary>Called when the player signed a character in or out.</summary>
    public void SignedIn(string name, CharacterId id, bool isSignedIn)
    {
        if (!isSignedIn)
        {
            _presence.Remove(id);
        }

        if (All.FirstOrDefault(character => character.Id == id)?.Name is { } known)
        {
            // Nothing else is known about a character who never wrote a log.
            All = !isSignedIn && Find(known)!.LastSeen == default ? All.Remove(Find(known)!) : All.Replace(Find(known)!, Find(known)! with { IsSignedIn = isSignedIn });
        }
        else if (isSignedIn)
        {
            All = Find(name) is { } unnumbered ? All.Replace(unnumbered, unnumbered with { Id = id, IsSignedIn = true })
                : All.Add(new Character(name, id, null, null, null, default, false, IsSignedIn: true));
        }
    }

    /// <summary>
    /// Called when ESI reports a character's location. The logs are faster, so what ESI knew before the last arrival is ignored. Returns true if the character moved.
    /// </summary>
    /// <param name="system">Null if it is not on the map.</param>
    /// <param name="place">The name of the location, if known.</param>
    public bool Located(CharacterId id, SystemId? system, string? place, DateTimeOffset time)
    {
        if (All.FirstOrDefault(character => character.Id == id) is not { } character
            || time < character.Since + (_byEsi.Contains(character.Name) ? TimeSpan.Zero : Ahead) || (character.System == system && character.Place == place))
        {
            return false;
        }

        _byEsi.Add(character.Name);
        All = All.Replace(character, character with { System = system, Place = place, Since = time });
        return character.System != system || character.System is null;
    }

    /// <summary>Called when ESI reports whether a character is online.</summary>
    public void Present(CharacterId id, bool isOnline, DateTimeOffset now) => _presence[id] = (isOnline, now);

    /// <summary>Works out who is online. Call this from time to time, because nothing is written when a client closes.</summary>
    /// <param name="windows">The characters with an open EVE window. Null if that cannot be determined here, in which case only the logs are used.</param>
    public void Refresh(DateTimeOffset now, IReadOnlySet<string>? windows)
    {
        var refreshed = All.Select(character =>
        {
            bool? present = character.Id is { } id && _presence.TryGetValue(id, out var presence) && now - presence.Time < PresenceHolds ? presence.IsOnline : null;
            bool online = now - character.LastSeen < Recent || windows?.Contains(character.Name) == true || (present ?? (windows is null && now - character.LastSeen < Quiet));
            return online == character.IsOnline ? character : character with { IsOnline = online };
        }).ToImmutableArray();
        if (!refreshed.SequenceEqual(All))
        {
            All = refreshed;
        }
    }

    /// <summary>Forgets everything from the logs. Signed-in characters stay.</summary>
    public void Clear() => All = [.. All.Where(character => character.IsSignedIn).Select(character => character with { LastSeen = default, IsOnline = false })];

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
