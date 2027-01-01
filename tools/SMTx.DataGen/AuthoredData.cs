using System.Collections.Immutable;
using System.Globalization;
using SMTx.Core.Maps;

namespace SMTx.DataGen;

/// <summary>The hand-kept files in <c>data/authored</c>. The name beside each ID is for the reader, and is only checked.</summary>
internal sealed record AuthoredData(
    IReadOnlyDictionary<int, string> IceBelts,
    IReadOnlyDictionary<int, string> JoveObservatories,
    IReadOnlyDictionary<int, string> JoveGates,
    IReadOnlyDictionary<int, string> HiddenRegions,
    IReadOnlyDictionary<int, (string Name, InvasionOutcome Outcome)> Invasion,
    IReadOnlyList<(int System, string Name, PointOfInterestKind Kind, LocalizedName Text)> PointsOfInterest,
    IReadOnlyDictionary<int, (string Name, PlanePosition Position)> LayoutCorrections,
    IReadOnlyDictionary<int, (string Name, string Faction)> RegionFactions,
    IReadOnlyList<(int Ship, string Name, string Nickname)> ShipNicknames,
    IReadOnlyDictionary<int, LocalizedName> StationPlaces,
    IReadOnlyList<(int Service, string Name)> StationServices,
    IReadOnlyList<(int System, string Name, Warzone Zone, PlanePosition Place, ImmutableArray<PlanePosition> Area)> Frontlines,
    IReadOnlyDictionary<int, (string Name, string Icon)> GroupIcons,
    IReadOnlyDictionary<int, (string Name, string Icon)> TypeIcons)
{
    public static AuthoredData Load(string folder) => new(
        Read(folder, "ice-belts.csv", "id,name", row => row[1]),
        Read(folder, "jove-observatories.csv", "id,name", row => row[1]),
        Read(folder, "jove-gates.csv", "id,name", row => row[1]),
        Read(folder, "hidden-regions.csv", "id,name", row => row[1]),
        Read(folder, "invasion.csv", "id,name,outcome", row => (row[1], Named<InvasionOutcome>(row[2]))),
        [.. Rows(folder, "points-of-interest.csv", "id,name,kind,en,de,es,fr,ja,ko,ru,zh")
            .Select(row => (Whole(row[0]), row[1], Named<PointOfInterestKind>(row[2]), LocalizedName.Create(row[3], new(row[4], row[5], row[6], row[7], row[8], row[9], row[10]))))],
        Read(folder, "layout-corrections.csv", "id,name,x,y", row => (row[1], new PlanePosition(Number(row[2]), Number(row[3])))),
        Read(folder, "region-factions.csv", "id,name,faction", row => (row[1], row[2])),
        [.. Rows(folder, "ship-nicknames.csv", "id,name,nickname").Select(row => (Whole(row[0]), row[1], row[2]))],
        Read(folder, "station-places.csv", "id,en,de,es,fr,ja,ko,ru,zh", row => LocalizedName.Create(row[1], new(row[2], row[3], row[4], row[5], row[6], row[7], row[8]))),
        [.. Rows(folder, "station-services.csv", "id,name").Select(row => (Whole(row[0]), row[1]))],
        [.. Rows(folder, "frontlines.csv", "id,name,warzone,x,y,area").Select(row => (Whole(row[0]), row[1], Named<Warzone>(row[2]), new PlanePosition(Number(row[3]), Number(row[4])), Corners(row[5])))],
        Read(folder, "overview-icons-of-groups.csv", "id,name,icon", row => (row[1], row[2])),
        Read(folder, "overview-icons-of-types.csv", "id,name,icon", row => (row[1], row[2])));

    private static Dictionary<int, T> Read<T>(string folder, string file, string header, Func<string[], T> convert)
    {
        var result = new Dictionary<int, T>();
        foreach (string[] row in Rows(folder, file, header))
        {
            if (!result.TryAdd(Whole(row[0]), convert(row)))
            {
                throw new DataGenException($"{file} lists {row[0]} twice.");
            }
        }

        return result;
    }

    private static IEnumerable<string[]> Rows(string folder, string file, string header)
    {
        string[] lines = File.ReadAllLines(Path.Combine(folder, file));
        if (lines.Length == 0 || lines[0] != header)
        {
            throw new DataGenException($"{file} must start with \"{header}\".");
        }

        int columns = header.Count(c => c == ',') + 1;
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length > 0)
            {
                // Quoting is not supported: the texts use other punctuation instead of commas.
                string[] row = lines[i].Split(',');
                yield return row.Length == columns ? row : throw new DataGenException($"{file}, line {i + 1}: expected {columns} columns, found {row.Length}.");
            }
        }
    }

    /// <summary>The X and Y of each corner, all separated by spaces.</summary>
    private static ImmutableArray<PlanePosition> Corners(string text)
    {
        double[] numbers = [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Number)];
        return numbers.Length % 2 == 0 && numbers.Length is 0 or >= 6 ? [.. numbers.Chunk(2).Select(corner => new PlanePosition(corner[0], corner[1]))]
            : throw new DataGenException($"\"{text}\" is not an area.");
    }

    private static T Named<T>(string text)
        where T : struct, Enum =>
        Enum.TryParse(text, out T value) && Enum.IsDefined(value) ? value : throw new DataGenException($"\"{text}\" is not one of {string.Join(", ", Enum.GetNames<T>())}.");

    private static int Whole(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : throw new DataGenException($"\"{text}\" is not an ID.");

    private static double Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : throw new DataGenException($"\"{text}\" is not a number.");
}
