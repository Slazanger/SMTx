using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text;

namespace SMTx.Core.Maps;

/// <summary>Finds systems by their name in any language, without regard to case or width.</summary>
public sealed class SystemNames
{
    private readonly FrozenDictionary<string, ImmutableArray<SystemId>> _byName;
    private readonly (string Name, SystemId System)[] _sorted;

    public SystemNames(MapData data)
    {
        var names = data.Systems.Where(system => !data[system.Region].Hidden)
            .SelectMany(system => Enum.GetValues<NameLanguage>().Select(language => Key(system.Name.In(language))).Distinct().Select(name => (Name: name, system.Id)))
            .ToArray();
        _byName = names.GroupBy(pair => pair.Name).ToFrozenDictionary(group => group.Key, group => group.Select(pair => pair.Id).ToImmutableArray());
        _sorted = [.. names.OrderBy(pair => pair.Name, StringComparer.Ordinal)];
        MostWords = _byName.Keys.Max(name => name.Count(c => c == ' ') + 1);
    }

    /// <summary>The number of words in the longest name.</summary>
    public int MostWords { get; }

    /// <summary>The systems with exactly this name. A few names mean two systems, in different languages.</summary>
    public ImmutableArray<SystemId> Named(string name) => _byName.GetValueOrDefault(Key(name), []);

    /// <summary>The system with exactly this name, or null if there is none or more than one.</summary>
    public SystemId? Find(string name) => Named(name) is [var only] ? only : null;

    /// <summary>The systems whose name begins like this. Letters alone must be a whole group of the name: "HED" is HED-GP, "HE" is not.</summary>
    public IReadOnlySet<SystemId> StartingWith(string start)
    {
        string key = Key(start);
        var found = new HashSet<SystemId>();
        int low = 0, high = _sorted.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (string.CompareOrdinal(_sorted[middle].Name, key) < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        bool letters = key.All(char.IsLetter);
        for (; low < _sorted.Length && _sorted[low].Name.StartsWith(key, StringComparison.Ordinal); low++)
        {
            string name = _sorted[low].Name;
            if (!letters || (name.Length > key.Length && !char.IsLetter(name[key.Length]) && name.Contains('-')))
            {
                found.Add(_sorted[low].System);
            }
        }

        return found;
    }

    /// <summary>One form for all ways to write a name. Clients in other languages put an asterisk after names dragged into chat.</summary>
    internal static string Key(string name) => name.Normalize(NormalizationForm.FormKC).Trim().TrimEnd('*').TrimEnd().ToUpperInvariant();
}
