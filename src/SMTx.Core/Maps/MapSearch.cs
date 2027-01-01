using System.Globalization;

namespace SMTx.Core.Maps;

public enum PlaceKind
{
    System,
    Constellation,
    Region,
}

/// <param name="Id">The system, constellation or region ID, depending on the kind.</param>
public readonly record struct Place(PlaceKind Kind, int Id, LocalizedName Name);

/// <summary>Finds systems, constellations and regions by part of their name, in either language, whichever one is shown.</summary>
public sealed class MapSearch
{
    private readonly Place[] _places;

    public MapSearch(MapData data)
    {
        var hidden = data.Regions.Where(r => r.Hidden).Select(r => r.Id).ToHashSet();
        _places =
        [
            .. data.Regions.Where(r => !r.Hidden).Select(r => new Place(PlaceKind.Region, r.Id.Value, r.Name)),
            .. data.Constellations.Where(c => !hidden.Contains(c.Region)).Select(c => new Place(PlaceKind.Constellation, c.Id.Value, c.Name)),
            .. data.Systems.Where(s => !hidden.Contains(s.Region)).Select(s => new Place(PlaceKind.System, s.Id.Value, s.Name)),
        ];
    }

    /// <summary>Best matches first: the whole name, then names that start with the text, then a word within the name, then any part.</summary>
    public IReadOnlyList<Place> Find(string text, int most)
    {
        text = text.Trim();
        return text.Length == 0 ? [] :
        [
            .. _places
                .Select(place => (Place: place, Rank: Languages.Min(language => Rank(language == NameLanguage.English ? place.Name.English : place.Name.Others?.In(language), text))))
                .Where(match => match.Rank < NoMatch)
                .OrderBy(match => match.Rank)
                .ThenBy(match => match.Place.Kind)
                .ThenBy(match => match.Place.Name.English, StringComparer.OrdinalIgnoreCase)
                .Take(most)
                .Select(match => match.Place),
        ];
    }

    private const int NoMatch = 4;

    // Every language, whichever one the app is shown in: players paste names from chats and sites in other languages.
    private static readonly NameLanguage[] Languages = Enum.GetValues<NameLanguage>();

    private static int Rank(string? name, string text)
    {
        int at = name is null ? -1 : CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth);
        return at < 0 ? NoMatch
            : at == 0 ? (name!.Length == text.Length ? 0 : 1)
            : name![at - 1] is ' ' or '-' ? 2 : 3;
    }
}
