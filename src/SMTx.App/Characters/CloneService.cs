using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Maps;

namespace SMTx.App.Characters;

/// <summary>A home station or jump clone in a system on the map.</summary>
/// <param name="Name">The player's name for the clone. Null for a home station, or if it has no name.</param>
public sealed record CloneLocation(SystemId System, bool IsHome, string Character, ClonePlace Place, string? Name = null);

/// <summary>Shows the home stations and jump clones of the player's characters on the maps, if the player wants that. It outlives the shell. Use it on the UI
/// thread.</summary>
public sealed class CloneService : IDisposable
{
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly LiveSituation _situation;
    private readonly SignInService _signIn;
    private readonly SettingsService _settings;

    public CloneService(MapWorkspace maps, LiveData live, LiveSituation situation, SignInService signIn, SettingsService settings)
    {
        (_maps, _live, _situation, _signIn, _settings) = (maps, live, situation, signIn, settings);
        signIn.Changed += Refresh;
        live.CharactersChanged += Refresh;
        settings.Changed += OnSettingsChanged;
        Refresh();
    }

    private MapLayers Layers => _settings.Current.Layers;

    public void Dispose()
    {
        _signIn.Changed -= Refresh;
        _live.CharactersChanged -= Refresh;
        _settings.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if ((before.Layers.Homes, before.Layers.Clones) != (Layers.Homes, Layers.Clones))
        {
            _signIn.Look();
            Refresh();
        }
    }

    private void Refresh()
    {
        ImmutableArray<CloneLocation> clones = !Layers.Homes && !Layers.Clones ? [] :
        [
            .. _live.Characters.Where(character => character.Id is not null).OrderBy(character => character.Name, StringComparer.CurrentCultureIgnoreCase)
                .SelectMany(character => _signIn.ClonesOf(character.Id!.Value) is { } state ? Of(character.Name, state) : []),
        ];
        _situation.Clones = _situation.Clones.SequenceEqual(clones) ? _situation.Clones : clones;
    }

    private IEnumerable<CloneLocation> Of(string character, CloneState state)
    {
        if (Layers.Homes && state.Home is { } home && _maps.SystemOf(home) is { } system)
        {
            yield return new(system, true, character, home);
        }

        foreach (var clone in Layers.Clones ? state.Jumps : [])
        {
            if (_maps.SystemOf(clone.Place) is { } there)
            {
                yield return new(there, false, character, clone.Place, clone.Name);
            }
        }
    }
}

internal static class ClonePlaces
{
    /// <summary>Null if it is unknown or not on the map.</summary>
    public static SystemId? SystemOf(this MapWorkspace maps, ClonePlace place) =>
        (maps.Data.FindStation(place.Id)?.System ?? place.System) is { } system && maps.Data.Find(system) is not null ? system : null;

    public static string NameOf(this MapWorkspace maps, ClonePlace place, WorldData world) =>
        maps.Data.FindStation(place.Id) is { } station ? station.NameIn(maps.Language, maps.Data[station.System].Name)
        : place.IsStructure ? place.Name ?? Strings.StructureUnnamed
        : world.NameOf(place.Id) ?? Strings.UnknownName;
}
