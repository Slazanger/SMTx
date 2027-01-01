using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>A route in the formats that the game understands.</summary>
public static class RouteText
{
    /// <summary>The game's type ID for an Ansiblex Jump Bridge.</summary>
    public const int AnsiblexType = 35841;

    /// <summary>
    /// For the game's chat, notes or a fleet's message of the day: every stop, and every jump that is not through a stargate, as links. In English, because
    /// pilots of every language read it.
    /// </summary>
    public static string InGame(Route route, MapData data)
    {
        var text = new StringBuilder("Waypoints\n==============\n");
        for (int i = 0; i < route.Steps.Length; i++)
        {
            var step = route.Steps[i];
            if (step.By is { Kind: not LinkKind.Stargate } link)
            {
                string way = $"{Name(data, link.From)} » {Name(data, link.To)}";
                text.Append(link.Kind == LinkKind.Ansiblex ? "Ansiblex: " : "Wormhole: ");
                text.Append(link is { Kind: LinkKind.Ansiblex, Structure: { } structure }
                    ? string.Create(CultureInfo.InvariantCulture, $"<url=showinfo:{AnsiblexType}//{structure}>{way}</url>")
                    : string.Create(CultureInfo.InvariantCulture, $"<url=showinfo:5//{link.From.Value}>{way}</url>"));
                text.Append('\n');
            }

            if (step.IsStop && i > 0)
            {
                text.Append(string.Create(CultureInfo.InvariantCulture, $"<url=showinfo:5//{step.System.Value}>{Name(data, step.System)}</url>\n"));
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// A jump route as plain text to share anywhere: the ship, the totals for the whole route, and every stop. In English, for the same reason.
    /// </summary>
    /// <param name="skill">The level of Jump Drive Calibration.</param>
    public static string Capital(JumpRoute route, JumpPlan plan, MapData data, JumpClass ship, int skill, JumpFuel fuel)
    {
        string level = ship == JumpClass.Ansiblex ? "" : string.Create(CultureInfo.InvariantCulture, $", JDC {skill}, JFC {fuel.Conservation}{(ship == JumpClass.Industrial && fuel.Industrial != IndustrialShip.Rorqual ? $", JF {fuel.Freighters}" : "")}");
        var text = new StringBuilder("Capital Route\n=============\n");
        text.Append(CultureInfo.InvariantCulture, $"{string.Join(" > ", plan.Waypoints.Prepend(plan.Start).Append(plan.End).Select(system => Name(data, system)))}\n");
        text.Append(CultureInfo.InvariantCulture, $"Ship: {(ship == JumpClass.Industrial ? fuel.Industrial.ToString() : Name(ship))}{level}, range {JumpDrive.Of(ship, skill).Range:0.00} LY\n");
        text.Append(CultureInfo.InvariantCulture, $"Jumps: {route.Jumps}, distance: {route.LightYears:0.00} LY, waiting: {Time(route.Waits)}{(fuel.For(route, ship) is { } isotopes ? string.Create(CultureInfo.InvariantCulture, $", isotopes: {isotopes:N0}") : "")}\n\n");
        for (int i = 0; i < route.Steps.Length; i++)
        {
            var step = route.Steps[i];
            text.Append(CultureInfo.InvariantCulture, $"{i}. {Name(data, step.System)}");
            if (i > 0)
            {
                text.Append(CultureInfo.InvariantCulture, $"  ({step.LightYears:0.00} LY{(step.Wait > TimeSpan.Zero ? $", wait {Time(step.Wait)} before" : "")})");
            }

            text.Append(plan.PickAt(step) is { } pick && plan.Picks[pick].IsWaypoint ? " - waypoint\n" : "\n");
        }

        return text.ToString();
    }

    /// <summary>
    /// The waypoints to set in the game: every stop, and every place where the game's own autopilot would not know the route: jump bridges, and systems with a
    /// wormhole or with Zarzakh behind them.
    /// </summary>
    /// <param name="everySystem">Include every system on the route, so that the game cannot take a different one.</param>
    public static ImmutableArray<long> GameWaypoints(Route route, bool everySystem = false)
    {
        var waypoints = ImmutableArray.CreateBuilder<long>();
        for (int i = 0; i < route.Steps.Length; i++)
        {
            var step = route.Steps[i];
            var next = i + 1 < route.Steps.Length ? route.Steps[i + 1].By : null;

            // The game cannot fly to Thera, and it does not need to be told the ship's location.
            bool isWanted = step.IsStop || everySystem || next is { Kind: LinkKind.Thera or LinkKind.Turnur } || step.System == RouteFinder.Zarzakh;
            if (i > 0 && isWanted && step.System != RouteFinder.Thera)
            {
                Add(step.System.Value);
            }

            if (next is { Kind: LinkKind.Ansiblex } bridge)
            {
                // If the jump bridge's ID is unknown, at least add the system that it is in.
                if (bridge.Structure is { } structure)
                {
                    Add(structure);
                }
                else if (i > 0)
                {
                    Add(step.System.Value);
                }
            }
        }

        return waypoints.ToImmutable();

        void Add(long id)
        {
            if (waypoints.Count == 0 || waypoints[^1] != id)
            {
                waypoints.Add(id);
            }
        }
    }

    private static string Name(JumpClass ship) => ship switch
    {
        JumpClass.Supercapital => "Titan or supercarrier",
        JumpClass.Capital => "Dreadnought, carrier or force auxiliary",
        JumpClass.CommandCarrier => "Command carrier",
        JumpClass.LancerDreadnought => "Lancer dreadnought",
        JumpClass.BlackOps => "Black ops",
        _ => "Ansiblex jump bridge",
    };

    // Part of a minute counts as a whole one, as in the app.
    private static string Time(TimeSpan time)
    {
        int minutes = (int)Math.Ceiling(Math.Round(time.TotalMinutes, 3));
        return minutes < 60 ? $"{minutes}m" : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60}h {minutes % 60:00}m");
    }

    private static string Name(MapData data, SystemId system) => data.Find(system)?.Name.English ?? (system == RouteFinder.Thera ? "Thera" : system.ToString());
}
