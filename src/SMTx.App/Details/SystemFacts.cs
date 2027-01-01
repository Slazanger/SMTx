using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.Details;

/// <param name="Services">What it offers, the most telling first.</param>
public sealed record StationItem(string Name, string Services);

/// <summary>A system one gate away.</summary>
/// <param name="Region">Only when it is in another region.</param>
/// <param name="Select">Makes it the selected system and leaves the map where it is.</param>
/// <param name="Show">Brings the map there too.</param>
public sealed record Neighbour(string Name, string Security, SKColor Colour, SKColor TextColour, string? Region, IRelayCommand Select, IRelayCommand Show)
{
    public string Summary => $"{Security} {Name}{(Region is null ? "" : $" · {Region}")}";
}

/// <summary>What the system is: where it lies, who holds it, its stations and its neighbours.</summary>
public sealed class SystemFacts(MapWorkspace maps, WorldData world, Situation situation, Navigation navigation, SettingsService settings) : DetailsPart(maps, navigation)
{
    private (SystemId System, MapOptions Options, IReadOnlyList<Neighbour> List)? _neighbours;

    /// <summary>Who holds the system. Null while nobody is known to.</summary>
    public string? Owner => WorldText.Owner(Claim, Maps, world) is { } owner ? $"{Strings.GroundOwner}: {owner}" : null;

    public NameMark? OwnerMark => NameMark.Of(situation, Claim?.Alliance, world.NameOf(Claim?.Alliance));

    /// <summary>What the overview says about the system. It has the same rows for every system.</summary>
    public IReadOnlyList<Fact> Summary => System is { } system ? Keep(SummaryOf(system)) : [];

    /// <summary>The NPC stations, from the star outwards.</summary>
    public IReadOnlyList<StationItem> Stations => System is { } system
        ? Keep(Maps.Data.StationsIn(system.Id).Select(station => new StationItem(station.NameIn(Maps.Language, system.Name), string.Join(" · ", station.Operation.Services.Select(Text)))))
        : [];

    /// <summary>All properties of the system.</summary>
    public IReadOnlyList<Fact> All => System is { } system ? Keep(FactsOf(system)) : [];

    public IReadOnlyList<Neighbour> Neighbours
    {
        get
        {
            if (System is not { } system)
            {
                return [];
            }

            var options = settings.Current.MapOptions;
            if (_neighbours is not { } known || known.System != system.Id || known.Options != options)
            {
                _neighbours = known = (system.Id, options, [.. Maps.Data.NeighboursOf(system.Id).Select(other => Make(other, system, options))]);
            }

            return known.List;
        }
    }

    public string NeighbourCount => Neighbours.Count.ToString(CultureInfo.CurrentCulture);

    private SystemClaim? Claim => System is { } system ? world.Sovereignty?.Find(system.Id) : null;

    private static string InvasionText(InvasionOutcome outcome) => outcome switch
    {
        InvasionOutcome.EdencomFortress => Strings.InvasionEdencomFortress,
        InvasionOutcome.EdencomMinorVictory => Strings.InvasionEdencomMinorVictory,
        InvasionOutcome.TriglavianMinorVictory => Strings.InvasionTriglavianMinorVictory,
        _ => "",
    };

    private Neighbour Make(SolarSystem other, SolarSystem system, MapOptions options)
    {
        var colour = MapTheme.Of(other.Security, options);
        return new(Text(other.Name), other.Security.ToShortText(), colour, MapTheme.TextOn(colour), other.Region == system.Region ? null : Text(Maps.Data[other.Region].Name),
            new RelayCommand(() => Navigation.Select(other.Id)), new RelayCommand(() => Navigation.ShowSystem(other.Id)));
    }

    private IEnumerable<Fact> SummaryOf(SolarSystem system)
    {
        yield return new(Strings.Security, Strings.Format(Strings.SecurityValue, system.Security.ToShortText(), system.Security.ToExactText(), WorldText.Of(system.Security.Class)));
        yield return new(Strings.Constellation, Text(Maps.Data[system.Constellation].Name));
        yield return new(Strings.Region, Text(Maps.Data[system.Region].Name));
        yield return new(Strings.GroundOwner, OwnerText()) { Mark = OwnerMark };
        yield return new(Strings.Faction, Maps.Data[system.Region].Faction is { } faction ? Text(faction) : Strings.FactionNone);
        yield return new(Strings.Radius, Strings.Format(Strings.RadiusValue, system.RadiusAu));
    }

    /// <summary>Who holds the system, or why nobody is named.</summary>
    private string OwnerText() => world.Sovereignty is null ? WorldText.WhyUnknown(world)
        : WorldText.Owner(Claim, Maps, world) is { } owner ? owner + (Claim!.IsCapital ? $"\n{Strings.OwnerCapital}" : "")
        : Strings.OwnerNotKnown;

    private IEnumerable<Fact> FactsOf(SolarSystem system)
    {
        string name = Text(system.Name), english = system.Name.English;
        yield return new(Strings.OrderName, name, name);
        if (english != name)
        {
            yield return new(Strings.EnglishName, english, english);
        }

        string id = system.Id.Value.ToString(CultureInfo.InvariantCulture);
        yield return new(Strings.SystemNumber, id, id);
        foreach (var fact in SummaryOf(system))
        {
            yield return fact.Label == Strings.Security ? fact with { Copy = system.Security.ToExactText() } : fact;
        }

        if (system.Invasion != InvasionOutcome.None)
        {
            yield return new(Strings.Invasion, InvasionText(system.Invasion));
        }

        string[] also = [.. new[]
        {
            (SystemFeatures.BlueStar, Strings.BlueStar), (SystemFeatures.IceBelt, Strings.IceBelt), (SystemFeatures.JoveObservatory, Strings.JoveObservatory), (SystemFeatures.JoveGate, Strings.JoveGate),
        }.Where(feature => system.Features.HasFlag(feature.Item1)).Select(feature => feature.Item2)];
        if (also.Length > 0)
        {
            yield return new(Strings.AlsoHere, string.Join("\n", also));
        }

        foreach (var point in Maps.Data.PointsOfInterest.Where(point => point.System == system.Id))
        {
            yield return new(point.Kind == PointOfInterestKind.MarketHub ? Strings.MarketHub : Strings.PointOfInterest, Text(point.Description));
        }
    }
}
