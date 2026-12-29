using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.DataGen;

/// <summary>Picks the ships out of CCP's list of everything.</summary>
internal static class ShipBuilder
{
    private const int ShipCategory = 6, SmartbombGroup = 72;

    public static ShipData Build(Export export, AuthoredData authored)
    {
        var classes = export.Groups.Where(group => group.Category == ShipCategory).ToDictionary(group => group.Id, group => Name(group.Name));
        var nicknames = authored.ShipNicknames.ToLookup(row => row.Ship, row => row.Nickname);
        var ships = export.Types.Where(type => type.Published && classes.ContainsKey(type.Group))
            .Select(type => new Ship(new(type.Id), Name(type.Name), classes[type.Group], [.. nicknames[type.Id]])).ToList();
        var known = ships.ToDictionary(ship => ship.Id.Value, ship => ship.Name.English);
        foreach (var (id, name, _) in authored.ShipNicknames)
        {
            if (known.GetValueOrDefault(id) != name)
            {
                throw new DataGenException($"ship-nicknames.csv calls ship {id} \"{name}\". The export has \"{known.GetValueOrDefault(id, "no such ship")}\".");
            }
        }

        int[] smartbombs = [.. export.Types.Where(type => type.Published && type.Group == SmartbombGroup).Select(type => type.Id)];
        if (smartbombs.Length == 0)
        {
            throw new DataGenException($"The export has no smartbombs in group {SmartbombGroup}. CCP may have changed its groups.");
        }

        return ships.Count > 0
            ? new ShipData(new MapDataSource(export.Release, export.Build), [.. ships], [.. smartbombs])
            : throw new DataGenException($"The export has no ships in category {ShipCategory}. CCP may have changed its categories.");
    }

    // New ships can lack translations. The English name then stands in.
    internal static LocalizedName Name(ExportTypeName name) =>
        LocalizedName.Create(name.En, new(name.De, name.Es, name.Fr, name.Ja, name.Ko, name.Ru, name.Zh));
}
