using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>A pair of Ansiblex Jump Bridges that lead to each other.</summary>
/// <param name="AtA">The ID of the structure in <paramref name="A"/>. Null if it was never given.</param>
/// <param name="IsOff">Routes do not use this jump bridge.</param>
public sealed record JumpBridge(SystemId A, SystemId B, long? AtA = null, long? AtB = null, bool IsOff = false)
{
    public bool IsComplete => AtA is not null && AtB is not null;

    public bool Touches(SystemId system) => A == system || B == system;
}

/// <summary>One end of a jump bridge, as given by a structure's name or a line in a list.</summary>
/// <param name="Structure">Null if unknown.</param>
public readonly record struct BridgeEnd(SystemId From, SystemId To, long? Structure);

/// <summary>Reads, writes and changes lists of jump bridges. A system has at most one jump bridge.</summary>
public static partial class JumpBridges
{
    /// <summary>Found in the name of every jump bridge: "From » To - Name".</summary>
    public const string Sign = "»";

    /// <summary>
    /// Merges what is known about one end. A known ID is never replaced by an unknown one. If a bridge now leads elsewhere, it replaces the old one.
    /// </summary>
    public static ImmutableArray<JumpBridge> With(this ImmutableArray<JumpBridge> bridges, BridgeEnd end)
    {
        if (end.From == end.To)
        {
            return bridges;
        }

        foreach (var bridge in bridges)
        {
            if (bridge.Touches(end.From) && bridge.Touches(end.To))
            {
                var known = bridge.A == end.From ? bridge with { AtA = end.Structure ?? bridge.AtA } : bridge with { AtB = end.Structure ?? bridge.AtB };
                return known == bridge ? bridges : bridges.Replace(bridge, known);
            }
        }

        return [.. bridges.Where(bridge => !bridge.Touches(end.From) && !bridge.Touches(end.To)), new JumpBridge(end.From, end.To, end.Structure)];
    }

    /// <summary>Every jump bridge that is in use, in each direction that the pilot may take.</summary>
    /// <param name="rights">Null if it does not matter who is travelling.</param>
    public static IEnumerable<TravelLink> Links(this IEnumerable<JumpBridge> bridges, BridgeRights? rights = null) => bridges.Where(bridge => !bridge.IsOff)
        .SelectMany(bridge => new[] { new TravelLink(bridge.A, bridge.B, LinkKind.Ansiblex, bridge.AtA), new TravelLink(bridge.B, bridge.A, LinkKind.Ansiblex, bridge.AtB) })
        .Where(link => rights is null || rights.From(link.From) != BridgeAccess.Refused);

    /// <summary>
    /// Finds jump bridges in a text: exports from SMT or this app, lists from other tools in the form "ID From --> To", or links copied in the game.
    /// </summary>
    /// <param name="unread">The number of lines that look like a jump bridge but name a system that does not exist.</param>
    public static ImmutableArray<BridgeEnd> Read(string text, SystemNames names, out int unread)
    {
        var ends = ImmutableArray.CreateBuilder<BridgeEnd>();

        // Links appear in the middle of a line, often several in one line.
        string rest = Links().Replace(text, link =>
        {
            Add(link.Groups["name"].Value, link.Groups["id"].Value);
            return "\n";
        });
        foreach (string line in rest.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0 && !trimmed.StartsWith('#') && Lines().Match(trimmed) is { Success: true } match)
            {
                Add(match.Groups["name"].Value, match.Groups["id"].Value);
            }
        }

        unread = ends.Count(end => end.From == end.To);
        ends.RemoveAll(end => end.From == end.To);
        return ends.ToImmutable();

        // A jump bridge that cannot be read leads from nowhere to nowhere, and is counted.
        void Add(string name, string id) =>
            ends.Add(OfName(name, names) is var (from, to) ? new BridgeEnd(from, to, long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out long structure) && structure > 0 ? structure : null) : default);
    }

    /// <summary>The two systems in a structure's name, such as "1DQ1-A » T5ZI-S - Example". Null if it is not the name of a jump bridge.</summary>
    public static (SystemId From, SystemId To)? OfName(string name, SystemNames names)
    {
        string[] parts = Arrows().Split(name, 2);
        if (parts.Length != 2 || names.Find(parts[0].Trim()) is not { } from)
        {
            return null;
        }

        // System names never contain " - ", so anything after it is the player's own text.
        string target = parts[1].Split(" - ", 2)[0].Trim();
        return names.Find(target) is { } to && to != from ? (from, to) : null;
    }

    /// <summary>The list in SMT's format, so that both apps and the usual web tools can read it.</summary>
    public static string Write(IEnumerable<JumpBridge> bridges, MapData map)
    {
        var text = new StringBuilder();
        var ends = bridges.SelectMany(bridge => new[] { new BridgeEnd(bridge.A, bridge.B, bridge.AtA), new BridgeEnd(bridge.B, bridge.A, bridge.AtB) })
            .Where(end => map.Find(end.From) is not null && map.Find(end.To) is not null)
            .GroupBy(end => map[map[end.From].Region].Name.English).OrderBy(region => region.Key, StringComparer.Ordinal);
        foreach (var region in ends)
        {
            text.Append("# ").Append(region.Key).Append('\n');
            foreach (var end in region.OrderBy(end => map[end.From].Name.English, StringComparer.Ordinal))
            {
                text.Append(string.Create(CultureInfo.InvariantCulture, $"{end.Structure ?? 0} {map[end.From].Name.English} --> {map[end.To].Name.English}\n"));
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    [GeneratedRegex("""<url="?showinfo:35841//(?<id>\d+)"?>(?<name>[^<]*)</url>""", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    // An ID at the start must have many digits, so that the start of a name is not mistaken for one.
    [GeneratedRegex("""^(?:(?<id>0|\d{7,})\s+)?(?<name>\S.*?\s*(?:»|-->|<->|→).*)$""")]
    private static partial Regex Lines();

    [GeneratedRegex("""\s*(?:»|-->|<->|→)\s*""")]
    private static partial Regex Arrows();
}
