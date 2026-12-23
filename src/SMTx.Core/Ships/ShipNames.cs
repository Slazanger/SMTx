using System.Collections.Frozen;
using SMTx.Core.Maps;

namespace SMTx.Core.Ships;

/// <summary>Finds ships and kinds of ships by name in any language.</summary>
public sealed class ShipNames
{
    /// <summary>What players call kinds of ships.</summary>
    private static readonly string[] Kinds =
        ["dictor", "ceptor", "inty", "hic", "hictor", "logi", "bomber", "dread", "super", "blops", "bops", "recon", "hac", "cov ops", "covops", "indy", "fax", "dessie", "destro", "bc", "t3c", "t3d", "af", "jf", "hauler", "cloaky"];

    private readonly FrozenDictionary<string, Ship> _ships;
    private readonly FrozenSet<string> _classes;

    public ShipNames(ShipData data)
    {
        var languages = Enum.GetValues<NameLanguage>();
        _ships = data.Ships.SelectMany(ship => languages.Select(language => (Name: SystemNames.Key(ship.Name.In(language)), Ship: ship))
                .Concat(ship.Nicknames.Select(name => (Name: SystemNames.Key(name), Ship: ship))))
            .DistinctBy(pair => pair.Name).ToFrozenDictionary(pair => pair.Name, pair => pair.Ship);
        _classes = data.Ships.Select(ship => ship.Class).Distinct().SelectMany(name => languages.Select(language => SystemNames.Key(name.In(language))))
            .Concat(Kinds.Select(SystemNames.Key)).SelectMany(name => new[] { name, name + "S" }).ToFrozenSet();
        MostWords = _ships.Keys.Concat(_classes).Max(name => name.Count(c => c == ' ') + 1);
    }

    public int MostWords { get; }

    /// <summary>Also finds "Rifters".</summary>
    public Ship? Find(string name)
    {
        string key = SystemNames.Key(name);
        return _ships.GetValueOrDefault(key) ?? (key.Length > 3 && key[^1] == 'S' ? _ships.GetValueOrDefault(key[..^1]) : null);
    }

    public bool IsClass(string name) => _classes.Contains(SystemNames.Key(name));
}
