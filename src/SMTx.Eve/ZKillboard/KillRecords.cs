using System.Text.Json.Serialization;
using SMTx.Core.Characters;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Ships;

namespace SMTx.Eve.ZKillboard;

// zKillboard's own form. What the app does not need is left out.
internal sealed record SequenceRecord([property: JsonRequired] long Sequence);

internal sealed record KillFileRecord([property: JsonRequired] long KillmailId, [property: JsonRequired] KillmailRecord Esi, ZkbRecord? Zkb, long UploadedAt);

internal sealed record KillmailRecord([property: JsonRequired] DateTimeOffset KillmailTime, [property: JsonRequired] int SolarSystemId, [property: JsonRequired] PartyRecord Victim, PartyRecord[]? Attackers);

internal sealed record PartyRecord(
    long? CharacterId, long? CorporationId, long? AllianceId, int? FactionId, int? ShipTypeId, int? WeaponTypeId, bool FinalBlow, PositionRecord? Position);

internal sealed record PositionRecord(double X, double Y, double Z);

internal sealed record ZkbRecord([property: JsonPropertyName("totalValue")] double TotalValue, [property: JsonPropertyName("npc")] bool Npc);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SequenceRecord))]
[JsonSerializable(typeof(KillFileRecord))]
internal sealed partial class KillJson : JsonSerializerContext;

/// <summary>Turns zKillboard's form into the app's own.</summary>
internal sealed class KillReader(MapData map, ShipKinds ships)
{
    /// <summary>
    /// A ship lands and jumps within a few kilometres of a gate, and a large bubble pulls it out of warp up to some hundred away. The nearest object that
    /// zKillboard names says nothing: it can be a gate at a distance of millions of kilometres.
    /// </summary>
    private const double AtGate = 500_000;

    public Kill Read(KillFileRecord file)
    {
        var (mail, attackers) = (file.Esi, file.Esi.Attackers ?? []);
        var system = new SystemId(mail.SolarSystemId);
        var victim = PartyOf(mail.Victim);
        var traits = KillTraits.None;
        if (file.Zkb?.Npc == true || !attackers.Any(attacker => attacker.CharacterId > 0))
        {
            traits |= KillTraits.Npc;
        }

        if (victim.Ship is { } ship && ShipKinds.IsPod(ship))
        {
            traits |= KillTraits.Pod;
        }

        if (attackers.Any(attacker => attacker.WeaponTypeId is { } weapon && ships.IsSmartbomb(weapon)))
        {
            traits |= KillTraits.Smartbombs;
        }

        if (attackers.Any(attacker => attacker.ShipTypeId is { } type && ships.MakesBubbles(new(type))))
        {
            traits |= KillTraits.Bubbles;
        }

        return new Kill(
            file.KillmailId, mail.KillmailTime, system, GateAt(system, mail.Victim.Position), victim, attackers.FirstOrDefault(attacker => attacker.FinalBlow) is { } last ? PartyOf(last) : null,
            [.. attackers.Where(attacker => attacker.CharacterId > 0).Select(attacker => new CharacterId(attacker.CharacterId!.Value)).Distinct()], attackers.Length, file.Zkb?.TotalValue ?? 0, traits);
    }

    private static KillParty PartyOf(PartyRecord party) => new(
        party.CharacterId is > 0 and { } character ? new(character) : null, party.CorporationId is > 0 and { } corporation ? new(corporation) : null,
        party.AllianceId is > 0 and { } alliance ? new(alliance) : null, party.FactionId is > 0 and { } faction ? new(faction) : null, party.ShipTypeId is > 0 and { } ship ? new(ship) : null);

    private SystemId? GateAt(SystemId system, PositionRecord? at)
    {
        SystemId? best = null;
        double nearest = AtGate * AtGate;
        if (at is not null)
        {
            foreach (var gate in map.StargatesIn(system))
            {
                double x = gate.Position.X - at.X, y = gate.Position.Y - at.Y, z = gate.Position.Z - at.Z, distance = (x * x) + (y * y) + (z * z);
                if (distance <= nearest)
                {
                    (best, nearest) = (gate.Destination, distance);
                }
            }
        }

        return best;
    }
}
