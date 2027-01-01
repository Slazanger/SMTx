using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Travel;

/// <summary>Describes routes in the player's language.</summary>
internal static class TravelText
{
    /// <summary>For panels, where a colour is only the edge of a row.</summary>
    private static readonly SKColor Grey = new(0xFF909AA6), Danger = new(0xFFFF4B4B);

    public static IReadOnlyList<Choice<RouteMode>> Modes => [new(RouteMode.Shortest, Strings.RouteShortest), new(RouteMode.Safest, Strings.RouteSafest), new(RouteMode.PreferLow, Strings.RoutePreferLow)];

    public static string Of(RouteMode mode) => Modes.FirstOrDefault(choice => choice.Value == mode)?.Name ?? mode.ToString();

    public static IReadOnlyList<Choice<HoleSize>> Sizes => [.. Enum.GetValues<HoleSize>().Select(size => new Choice<HoleSize>(size, Of(size)))];

    public static string Of(JumpClass ship) => Ships.FirstOrDefault(choice => choice.Value == ship)?.Name ?? ship.ToString();

    public static IReadOnlyList<Choice<JumpClass>> Ships =>
    [
        new(JumpClass.Supercapital, Strings.ShipSupercapital), new(JumpClass.Capital, Strings.ShipCapital), new(JumpClass.CommandCarrier, Strings.ShipCommandCarrier),
        new(JumpClass.LancerDreadnought, Strings.ShipLancer), new(JumpClass.BlackOps, Strings.ShipBlackOps), new(JumpClass.Industrial, Strings.ShipIndustrial),
        new(JumpClass.Ansiblex, Strings.ShipAnsiblex),
    ];

    public static IReadOnlyList<Choice<IndustrialShip>> Industrials =>
    [
        new(IndustrialShip.Anshar, Strings.ShipAnshar), new(IndustrialShip.Ark, Strings.ShipArk), new(IndustrialShip.Nomad, Strings.ShipNomad),
        new(IndustrialShip.Rhea, Strings.ShipRhea), new(IndustrialShip.Rorqual, Strings.ShipRorqual),
    ];

    public static string Of(HoleSize size) => size switch
    {
        HoleSize.Small => Strings.HoleSmall,
        HoleSize.Medium => Strings.HoleMedium,
        HoleSize.Large => Strings.HoleLarge,
        HoleSize.ExtraLarge => Strings.HoleExtraLarge,
        _ => Strings.HoleCapital,
    };

    /// <summary>How a ship gets there. Null for a stargate, which is what everybody expects.</summary>
    public static string? Of(TravelLink? link) => link?.Kind switch
    {
        LinkKind.Ansiblex => Strings.ByBridge,
        LinkKind.Thera or LinkKind.Turnur => Strings.ByWormhole,
        _ => null,
    };

    /// <summary>What a character needs to know about a jump bridge before using it. Null if they may use it in both directions, or if there is no character.</summary>
    public static string? Of(JumpBridge bridge, BridgeRights rights, string? character, MapWorkspace maps) => character is null ? null : (rights.From(bridge.A), rights.From(bridge.B)) switch
    {
        (BridgeAccess.Allowed, BridgeAccess.Allowed) => null,
        (BridgeAccess.Allowed, BridgeAccess.Refused) => Strings.Format(Strings.BridgeOnlyFrom, character, maps.Name(bridge.A)),
        (BridgeAccess.Refused, BridgeAccess.Allowed) => Strings.Format(Strings.BridgeOnlyFrom, character, maps.Name(bridge.B)),
        (BridgeAccess.Refused, BridgeAccess.Refused) => Strings.Format(Strings.BridgeRefused, character),
        _ => Strings.Format(Strings.BridgeNotKnown, character),
    };

    /// <summary>The same for a jump starting in a particular system.</summary>
    public static string? Of(BridgeAccess access, string? character) => character is null ? null : access switch
    {
        BridgeAccess.Refused => Strings.Format(Strings.BridgeRefused, character),
        BridgeAccess.Unknown => Strings.Format(Strings.BridgeNotKnown, character),
        _ => null,
    };

    /// <summary>All connections out of a system other than its stargates.</summary>
    /// <param name="character">The character who wants to travel. Null for none.</param>
    public static IEnumerable<(string Label, string Text)> Connections(this RouteService routes, SystemId system, MapWorkspace maps, DateTimeOffset now, string? character)
    {
        string? access = Of(routes.RightsOf(character).From(system), character);
        foreach (var bridge in routes.Bridges.Where(bridge => bridge.A == system || bridge.B == system))
        {
            yield return (Strings.ShipAnsiblex, $"» {maps.Name(bridge.A == system ? bridge.B : bridge.A)}{(bridge.IsOff ? $" ({Strings.BridgeOff})" : access is not null ? $" ({access})" : "")}");
        }

        foreach (var hole in routes.Holes.Where(hole => hole.System == system || hole.Hub == system))
        {
            string hub = maps.Name(hole.Hub), other = hole.Hub == system ? maps.Data.Find(hole.System) is null ? hole.SystemName : maps.Name(hole.System) : hub;
            yield return (Strings.HoleHere, $"» {other}\n{Strings.Format(Strings.HoleSignatures, hub, hole.HubSignature, hole.Signature)}\n{(hole.Size is { } size ? Of(size) : Strings.HoleUnknown)} · {Strings.Format(Strings.HoleLeft, WorldText.Length(hole.Expires - now))}");
        }
    }

    public static string? Of(Danger danger)
    {
        var parts = new List<string>();
        foreach (var (kind, text) in new[] { (DangerKinds.Camp, Strings.DangerCamp), (DangerKinds.CampNearby, Strings.DangerCampNearby), (DangerKinds.Gang, Strings.DangerGang), (DangerKinds.Hostiles, Strings.DangerHostiles) })
        {
            if (danger.Kinds.HasFlag(kind))
            {
                parts.Add(text);
            }
        }

        if (danger.Kills > 0)
        {
            parts.Add(Strings.Format(Strings.DangerKills, danger.Kills));
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : null;
    }

    public static string LightYears(double distance) => Strings.Format(Strings.LightYears, distance.ToString("N2", Strings.Culture));

    public static string Amount(long count) => count.ToString("N0", Strings.Culture);

    /// <summary>A travel time in hours and minutes, such as 28m or 1h 03m. Part of a minute is rounded up.</summary>
    public static string Time(TimeSpan time)
    {
        int minutes = (int)Math.Ceiling(Math.Round(time.TotalMinutes, 3));
        return minutes < 60 ? Strings.Format(Strings.TimeMinutes, minutes) : Strings.Format(Strings.TimeHoursMinutes, minutes / 60, (minutes % 60).ToString("00", Strings.Culture));
    }

    public static SystemLook LookOf(this MapWorkspace maps, SystemId system)
    {
        var colour = maps.ColourOf(system, maps.Options);
        var found = maps.Data.Find(system);
        return new SystemLook(maps.Name(system), found?.Security.ToShortText() ?? "?", colour, MapTheme.TextOn(colour), found is null ? Strings.OffTheMap : maps.Data[found.Region].Name.In(maps.Language));
    }

    /// <summary>A system's security and region.</summary>
    public static string Place(this MapWorkspace maps, SystemId system) =>
        maps.Data.Find(system) is { } found ? $"{found.Security.ToShortText()} · {maps.Data[found.Region].Name.In(maps.Language)}" : Strings.OffTheMap;

    public static SKColor ColourOf(this MapWorkspace maps, SystemId system, MapOptions options) => maps.Data.Find(system) is { } found ? MapTheme.Of(found.Security, options) : Grey;

    public static SKColor ColourOf(Danger danger, SKColor usual) => danger.Kinds is DangerKinds.None or DangerKinds.CampNearby ? usual : Danger;
}
