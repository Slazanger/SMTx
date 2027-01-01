using System.Collections.Frozen;

namespace SMTx.Core.Organisations;

/// <summary>A character's corporation, and its alliance if it is in one.</summary>
public sealed record Affiliation(CorporationId Corporation, AllianceId? Alliance);

/// <param name="Id">The ID of an alliance, corporation, faction or character.</param>
/// <param name="Standing">From -10 to 10.</param>
public readonly record struct Contact(long Id, double Standing);

public enum StandingLevel
{
    Terrible,
    Bad,
    Neutral,
    Good,
    Excellent,
}

/// <summary>The standings of one character, with their corporation and alliance, towards others.</summary>
public sealed class Standings
{
    public const double Own = 10;

    private readonly FrozenDictionary<long, double> _known;

    /// <summary>
    /// If the same contact is in several lists, the personal one takes precedence, then the corporation's, then the alliance's.
    /// The character's own alliance and corporation are always friends.
    /// </summary>
    public Standings(Affiliation own, IEnumerable<Contact> personal, IEnumerable<Contact> corporation, IEnumerable<Contact> alliance)
    {
        var known = new Dictionary<long, double>();
        foreach (var contact in alliance.Concat(corporation).Concat(personal))
        {
            known[contact.Id] = contact.Standing;
        }

        known[own.Corporation.Value] = Own;
        if (own.Alliance is { } allies)
        {
            known[allies.Value] = Own;
        }

        _known = known.ToFrozenDictionary();
    }

    /// <summary>Null if neither is a contact. The alliance takes precedence over the corporation.</summary>
    public double? Of(AllianceId? alliance, CorporationId? corporation) =>
        alliance is { } a && _known.TryGetValue(a.Value, out double standing) ? standing
        : corporation is { } c && _known.TryGetValue(c.Value, out standing) ? standing
        : null;

    /// <summary>The five levels that EVE has colours for.</summary>
    public static StandingLevel LevelOf(double? standing) => standing switch
    {
        <= -7.5 => StandingLevel.Terrible,
        < 0 => StandingLevel.Bad,
        >= 7.5 => StandingLevel.Excellent,
        > 0 => StandingLevel.Good,
        _ => StandingLevel.Neutral,
    };
}
