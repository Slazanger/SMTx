using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.DataGen;

/// <summary>Picks the ships, and everything else that can be lost in a kill, out of CCP's list of all types.</summary>
internal static class ShipBuilder
{
    private const int ShipCategory = 6, SmartbombGroup = 72;

    // Deployables, starbases, sovereignty structures, orbitals, Upwell structures and fighters.
    private static readonly HashSet<int> OtherCategories = [22, 23, 40, 46, 65, 87];

    // Customs offices and pirate structures. CCP does not mark them as published, but they are in space and can be destroyed.
    private static readonly HashSet<int> UnpublishedGroups = [1025, 1876, 1924, 4644];

    public static ShipData Build(Export export, AuthoredData authored)
    {
        CheckNames("overview-icons-of-groups.csv", authored.GroupIcons, export.Groups.ToDictionary(group => group.Id, group => group.Name.En));
        CheckNames("overview-icons-of-types.csv", authored.TypeIcons, export.Types.ToDictionary(type => type.Id, type => type.Name.En));
        var classes = export.Groups.Where(group => group.Category == ShipCategory).ToDictionary(group => group.Id, group => Name(group.Name));
        var otherClasses = export.Groups.Where(group => OtherCategories.Contains(group.Category)).ToDictionary(group => group.Id, group => Name(group.Name));
        var nicknames = authored.ShipNicknames.ToLookup(row => row.Ship, row => row.Nickname);
        var ships = export.Types.Where(type => type.Published && classes.ContainsKey(type.Group))
            .Select(type => new Ship(new(type.Id), Name(type.Name), classes[type.Group], [.. nicknames[type.Id]], IconOf(type))).ToList();
        var others = export.Types.Where(type => (type.Published || UnpublishedGroups.Contains(type.Group)) && otherClasses.ContainsKey(type.Group))
            .Select(type => new Ship(new(type.Id), Name(type.Name), otherClasses[type.Group], [], IconOf(type)));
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
            ? new ShipData(new MapDataSource(export.Release, export.Build), [.. ships], [.. smartbombs], [.. others])
            : throw new DataGenException($"The export has no ships in category {ShipCategory}. CCP may have changed its categories.");

        string? IconOf(ExportType type) =>
            authored.TypeIcons.TryGetValue(type.Id, out var own) ? own.Icon : authored.GroupIcons.TryGetValue(type.Group, out var shared) ? shared.Icon : null;
    }

    private static void CheckNames(string file, IReadOnlyDictionary<int, (string Name, string Icon)> rows, Dictionary<int, string> known)
    {
        foreach (var (id, (name, _)) in rows)
        {
            if (known.GetValueOrDefault(id) != name)
            {
                throw new DataGenException($"{file} calls {id} \"{name}\". The export has \"{known.GetValueOrDefault(id, "nothing with that ID")}\".");
            }
        }
    }

    // New ships may not be translated yet. The English name is used instead.
    internal static LocalizedName Name(ExportTypeName name) =>
        LocalizedName.Create(name.En, new(name.De, name.Es, name.Fr, name.Ja, name.Ko, name.Ru, name.Zh));
}
