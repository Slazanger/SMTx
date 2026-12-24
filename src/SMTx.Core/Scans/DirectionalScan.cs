using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using SMTx.Core.Ships;

namespace SMTx.Core.Scans;

/// <summary>How many of one kind of ship are there.</summary>
/// <param name="Near">So many of them are close enough that the game gives the distance in kilometres.</param>
public sealed record ScannedShip(Ship Ship, int Count, int Near);

/// <summary>How many of something that is no ship are there, by its name in the language of the game.</summary>
public sealed record ScannedThing(string Type, int Count);

/// <summary>What the directional scanner of the game saw. It copies the type ID, name, type and distance of each thing, with tabs between.</summary>
/// <param name="Ships">The most common first. Without capsules.</param>
/// <param name="Capsules">Pilots without a ship.</param>
public sealed partial record DirectionalScan(ImmutableArray<ScannedShip> Ships, int Capsules, ImmutableArray<ScannedThing> Others)
{
    public int ShipCount => Ships.Sum(ship => ship.Count);

    /// <summary>Null if the text is something else.</summary>
    public static DirectionalScan? Read(string text, ShipKinds ships)
    {
        var things = new List<(int Type, string Name, bool IsNear)>();
        foreach (string line in text.Split('\n'))
        {
            string[] cells = line.Split('\t');
            if (cells.Length == 4 && int.TryParse(cells[0], NumberStyles.None, CultureInfo.InvariantCulture, out int type))
            {
                things.Add((type, cells[2].Trim(), Metres().IsMatch(cells[3].Trim())));
            }
        }

        if (things.Count == 0)
        {
            return null;
        }

        var found = things.Select(thing => (thing.Name, thing.IsNear, Ship: ships.Find(new(thing.Type)))).ToList();
        return new(
            [
                .. found.Where(thing => thing.Ship is { } ship && !ShipKinds.IsPod(ship.Id)).GroupBy(thing => thing.Ship!.Id).Select(group => new ScannedShip(group.First().Ship!, group.Count(), group.Count(thing => thing.IsNear)))
                    .OrderByDescending(ship => ship.Count).ThenBy(ship => ship.Ship.Name.English, StringComparer.Ordinal),
            ],
            found.Count(thing => thing.Ship is { } ship && ShipKinds.IsPod(ship.Id)),
            [
                .. found.Where(thing => thing.Ship is null).GroupBy(thing => thing.Name).Select(group => new ScannedThing(group.Key, group.Count()))
                    .OrderByDescending(thing => thing.Count).ThenBy(thing => thing.Type, StringComparer.Ordinal),
            ]);
    }

    // Kilometres or metres in any language of the game. The other unit is AU, and "-" stands for no distance at all.
    [GeneratedRegex(@"\d\s*(km|m|км|м|キロメートル|メートル|킬로미터|미터|公里|千米|米)$", RegexOptions.IgnoreCase)]
    private static partial Regex Metres();
}
