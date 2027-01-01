using System.Globalization;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Routes;

/// <summary>The results of SMT's own router for a fixed set of routes, read from smt-routes.txt.</summary>
internal static class SmtRoutes
{
    private static readonly SystemNames Names = new(ShippedMap.Load());

    /// <param name="kind">"gate": the options are the mode and the links. "capital": the options are the range in light years and the system to avoid. An empty path
    /// means that there is no route.</param>
    public static IEnumerable<(SystemId From, SystemId To, string Option, string Extra, SystemId[] Path, string Text)> Of(string kind) =>
        File.ReadLines(Path.Combine(ProjectFile.FindRoot(), "tests", "SMTx.Core.Tests", "Routes", "smt-routes.txt"))
            .Select(line => line.Split('|')).Where(parts => parts[0] == kind)
            .Select(parts => (Id(parts[1]), Id(parts[2]), parts[3], parts[4], parts[5].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(id => new SystemId(int.Parse(id, CultureInfo.InvariantCulture))).ToArray(), string.Join('|', parts)));

    /// <summary>A route in the same format.</summary>
    public static IEnumerable<SystemId> PathOf(Route route) => route.Unreachable is null ? route.Steps.Select(step => step.System) : [];

    public static SystemId Id(string name) => Names.Find(name) ?? throw new ArgumentException($"There is no system {name}.");
}
