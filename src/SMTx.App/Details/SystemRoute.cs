using System.Globalization;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Travel;
using SMTx.App.World;

namespace SMTx.App.Details;

/// <summary>The active character's location and route.</summary>
public sealed class SystemRoute(MapWorkspace maps, LiveData live, TravelService travel, Navigation navigation) : DetailsPart(maps, navigation)
{
    /// <summary>The character that a destination is set for. Null if there is only one character, or none.</summary>
    public string? ForWhom => live.Characters.Length > 1 && live.ActiveCharacter is { } character ? $"{Strings.ForCharacter}: {character.Name}" : null;

    public string Title => travel.Routes.Traveller is { } traveller ? $"{Strings.CurrentRoute} · {traveller}" : Strings.CurrentRoute;

    public bool HasRoute => !travel.Routes.Stops.IsEmpty;

    /// <summary>The active character's location and route, as far as they are known.</summary>
    public IReadOnlyList<Fact> Facts => Keep(FactsOf(travel.Routes));

    private IEnumerable<Fact> FactsOf(RouteService routes)
    {
        if (routes.Traveller is { } traveller && routes.PlaceOf(traveller) is { } place)
        {
            yield return new(Strings.CurrentSystem, Maps.Name(place));
        }

        if (routes.HasOwnStart && routes.Start is { } start)
        {
            yield return new(Strings.JumpStart, Maps.Name(start));
        }

        if (routes.Stops is not [.., var last])
        {
            yield break;
        }

        yield return new(Strings.CharacterDestination, Maps.Name(last));
        if (routes.Route.Jumps > 0)
        {
            yield return new(Strings.ValueTravel, routes.Route.Jumps.ToString(CultureInfo.CurrentCulture));
        }

        string? state = routes.Start is null ? Strings.RouteNoStart
            : routes.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, Maps.Name(stop))
            : travel.Game.RouteNews;
        if (state is not null)
        {
            yield return new(Strings.RouteStatus, state);
        }
    }
}
