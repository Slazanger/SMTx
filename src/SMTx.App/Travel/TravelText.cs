using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Travel;

/// <summary>Says things about routes in the player's language.</summary>
internal static class TravelText
{
    /// <summary>In a panel, where a colour is only the edge of a row.</summary>
    private static readonly SKColor Grey = new(0xFF909AA6), Danger = new(0xFFFF4B4B);

    public static IReadOnlyList<Choice<RouteMode>> Modes => [new(RouteMode.Shortest, Strings.RouteShortest), new(RouteMode.Safest, Strings.RouteSafest), new(RouteMode.PreferLow, Strings.RoutePreferLow)];

    public static IReadOnlyList<Choice<HoleSize>> Sizes => [.. Enum.GetValues<HoleSize>().Select(size => new Choice<HoleSize>(size, Of(size)))];

    public static IReadOnlyList<Choice<JumpClass>> Ships =>
    [
        new(JumpClass.Supercapital, Strings.ShipSupercapital), new(JumpClass.Capital, Strings.ShipCapital), new(JumpClass.CommandCarrier, Strings.ShipCommandCarrier),
        new(JumpClass.LancerDreadnought, Strings.ShipLancer), new(JumpClass.BlackOps, Strings.ShipBlackOps), new(JumpClass.Industrial, Strings.ShipIndustrial),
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

    /// <summary>The security and region of a system.</summary>
    public static string Place(this MapWorkspace maps, SystemId system) =>
        maps.Data.Find(system) is { } found ? $"{found.Security.ToShortText()} · {maps.Data[found.Region].Name.In(maps.Language)}" : Strings.OffTheMap;

    public static SKColor ColourOf(this MapWorkspace maps, SystemId system, MapOptions options) => maps.Data.Find(system) is { } found ? MapTheme.Of(found.Security, options) : Grey;

    public static SKColor ColourOf(Danger danger, SKColor usual) => danger.Kinds is DangerKinds.None or DangerKinds.CampNearby ? usual : Danger;
}
