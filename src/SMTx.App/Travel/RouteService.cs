using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>
/// The destinations of all the player's characters, and the active character's route. It outlives the shell. Use it on the UI thread. The waypoints are forgotten when
/// the app closes.
/// </summary>
public sealed class RouteService : IDisposable
{
    /// <summary>The key for planning without a character.</summary>
    private const string Nobody = "";

    private readonly MapData _map;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly SettingsService _settings;
    private readonly RouteFinder _finder;
    private readonly Dictionary<string, Plan> _plans = [];

    /// <summary>The jump bridges that each character may use, at least for everybody with a route. Cleared when that may have changed.</summary>
    private readonly Dictionary<string, ImmutableArray<TravelLink>> _usable = [];
    private IDisposable? _holesUse, _activityUse, _bridgesUse;
    private KillPicture? _seenKills;
    private ImmutableArray<SystemId> _hostiles = [];
    private int _openHoles;
    private bool _disposed;

    public RouteService(MapData map, LiveData live, WorldData world, LiveSituation situation, SettingsService settings)
    {
        (_map, _live, _world, _situation, _settings, _finder) = (map, live, world, situation, settings, new RouteFinder(map));
        Bridges = Settings.Network.Read(map);
        Avoided = FindAvoided();
        live.CharactersChanged += OnCharactersChanged;
        live.Ticked += OnTicked;
        world.Changed += OnWorldChanged;
        situation.KillsChanged += OnDangerChanged;
        situation.MarksChanged += OnDangerChanged;
        settings.Changed += OnSettingsChanged;
        KnowCharacters();
        Renew();
    }

    /// <summary>The route, the dangers on it, the bridges or the wormholes have changed.</summary>
    public event Action? Changed;

    /// <summary>The player changed the destination or waypoints of these characters. Not raised when only the route between them changes.</summary>
    public event Action<ImmutableArray<string>>? Planned;

    /// <summary>The available connections changed for these characters: the player turned a jump bridge off, or another alliance now holds its system.</summary>
    public event Action<ImmutableArray<string>>? RouteChanged;

    /// <summary>The active character's route.</summary>
    public Route Route { get; private set; } = Route.None;

    /// <summary>The less dangerous route, or the shorter one if the player is avoiding danger. Null if there is no other.</summary>
    public Route? Other { get; private set; }

    public RouteDangers Dangers { get; private set; } = RouteDangers.None;

    public ImmutableArray<JumpBridge> Bridges { get; private set; }

    /// <summary>Every system that the player avoids, either individually or as part of a larger area.</summary>
    public ImmutableHashSet<SystemId> Avoided { get; private set; }

    /// <summary>Wormholes that are still open.</summary>
    public ImmutableArray<WormholeLink> Holes => _world.Wormholes is { } list ? [.. list.Links.Where(link => link.Expires > _live.Now)] : [];

    public ImmutableArray<SystemId> Stops => [.. Current.Stops];

    /// <summary>The player chose where the route starts. Otherwise it starts at the active character's location.</summary>
    public bool HasOwnStart => Current.Start is not null;

    public SystemId? Start => StartOf(Key);

    /// <summary>The character whose route this is. Null if there is none.</summary>
    public string? Traveller => Key == Nobody ? null : Key;

    /// <summary>The settings that apply to the active character: their own route options if they have any, and the shared settings for the rest.</summary>
    public TravelSettings Settings => SettingsOf(Key);

    /// <summary>There are several characters, so it matters whose options these are.</summary>
    public bool HasSeveral => _live.Characters.Length > 1;

    /// <summary>The active character has their own route options.</summary>
    public bool HasOwnRouteOptions
    {
        get => _live.SettingsOf(Key).RouteOptions is not null;
        set
        {
            if (value != HasOwnRouteOptions && Traveller is { } traveller)
            {
                // Start with the options used so far.
                var used = Settings.Own;
                _settings.ChangeCharacter(traveller, s => s.WithOwnRouteOptions(value, used));
            }
        }
    }

    private string Key => _live.ActiveCharacter?.Name ?? Nobody;

    /// <summary>Every character's route can be shown in an overlay, so dangers have to be known for all of them.</summary>
    private bool AnybodyTravels => _plans.Values.Any(plan => plan.Stops.Count > 0);

    private Plan Current => _plans.GetValueOrDefault(Key) ?? new();

    /// <param name="all">For every character, not just the active one.</param>
    public void SetDestination(SystemId system, bool all = false) => Change(WhoOf(all), plan => SetDestination(plan, system));

    public void AddStop(SystemId system, bool all = false) => Change(WhoOf(all), plan => AddStop(plan, system));

    /// <summary>For one character, active or not.</summary>
    public void SetDestination(SystemId system, string character) => SetDestination(system, [character]);

    /// <summary>For the given characters, whichever one is active.</summary>
    public void SetDestination(SystemId system, ImmutableArray<string> characters) => Change(characters, plan => SetDestination(plan, system));

    public void AddStop(SystemId system, string character) => AddStop(system, [character]);

    public void AddStop(SystemId system, ImmutableArray<string> characters) => Change(characters, plan => AddStop(plan, system));

    public void Clear(string character) => Clear([character]);

    public void Clear(ImmutableArray<string> characters) => Change(characters, Clear);

    public void RemoveStop(int index) => Change([Key], plan =>
    {
        if (index >= 0 && index < plan.Stops.Count)
        {
            plan.Stops.RemoveAt(index);
        }
    });

    public void MoveStop(int index, int by) => Change([Key], plan =>
    {
        int to = index + by;
        if (index >= 0 && index < plan.Stops.Count && to >= 0 && to < plan.Stops.Count)
        {
            (plan.Stops[index], plan.Stops[to]) = (plan.Stops[to], plan.Stops[index]);
        }
    });

    /// <summary>Starts the route somewhere other than the character's location. Null goes back to that location.</summary>
    public void StartAt(SystemId? system) => Change([Key], plan => plan.Start = system);

    public void Clear(bool all = false) => Change(WhoOf(all), Clear);

    /// <summary>The route of any character.</summary>
    public Route Find(string character) => StartOf(character) is { } start && _plans.GetValueOrDefault(character) is { Stops.Count: > 0 } plan
        ? _finder.Plan(start, plan.Stops, Rules(character, SettingsOf(character).AroundDanger))
        : Route.None;

    /// <summary>Which jump bridges a character may use. Everything is unknown if there is no character.</summary>
    public BridgeRights RightsOf(string? character) =>
        character is not null && _live.Characters.FirstOrDefault(other => other.Name == character)?.Id is { } id ? new(_world.AffiliationOf(id), _world.Sovereignty) : BridgeRights.Unknown;

    /// <summary>A character's remaining waypoints, ending with the destination.</summary>
    public ImmutableArray<SystemId> StopsOf(string character) => _plans.GetValueOrDefault(character) is { } plan ? [.. plan.Stops] : [];

    public bool HasStops(string character) => _plans.GetValueOrDefault(character)?.Stops.Count > 0;

    /// <summary>The route starts somewhere other than the character's location, so it is only a plan.</summary>
    public bool IsOnlyPlan(string character) => _plans.GetValueOrDefault(character)?.Start is not null;

    /// <summary>The character's location.</summary>
    public SystemId? PlaceOf(string character) => PlaceOf(_live.Characters.FirstOrDefault(other => other.Name == character));

    public bool IsAvoided(int id) => Settings.Avoided?.Contains(id) == true;

    /// <param name="id">The ID of a system, constellation or region.</param>
    public void Avoid(int id, bool avoid)
    {
        if (avoid != IsAvoided(id))
        {
            ChangeSettings(s => s with { Avoided = avoid ? [.. s.Avoided ?? [], id] : [.. (s.Avoided ?? []).Where(other => other != id)] });
        }
    }

    /// <summary>Adds jump bridges from any source.</summary>
    /// <returns>How many are new or have more information than before.</returns>
    public int Learn(IEnumerable<BridgeEnd> ends)
    {
        var learnt = ends.Aggregate(Bridges, (bridges, end) => bridges.With(end));
        int changes = learnt.Except(Bridges).Count();
        if (changes > 0)
        {
            Save(learnt);
        }

        return changes;
    }

    public void Switch(JumpBridge bridge, bool isOff) => Save([.. Bridges.Select(other => other == bridge ? bridge with { IsOff = isOff } : other)]);

    public void Forget(JumpBridge bridge) => Save(Bridges.Remove(bridge));

    public void ForgetBridges() => Save([]);

    /// <summary>Changes the route options in use: the active character's own, or the shared ones.</summary>
    public void ChangeRouteOptions(Func<RouteOptions, RouteOptions> change)
    {
        if (HasOwnRouteOptions)
        {
            _settings.ChangeCharacter(Key, s => s with { RouteOptions = change(Settings.Own) });
        }
        else
        {
            ChangeSettings(s => s.With(change(s.Own)));
        }
    }

    /// <summary>Changes the shared settings.</summary>
    public void ChangeSettings(Func<TravelSettings, TravelSettings> change) => _settings.Change(s => s with { Travel = change(s.Travel) });

    /// <summary>What the maps show.</summary>
    public MapLayers Layers => _settings.Current.Layers;

    public void ChangeLayers(Func<MapLayers, MapLayers> change) => _settings.ChangeLayers(change);

    public void Dispose()
    {
        _disposed = true;
        _live.CharactersChanged -= OnCharactersChanged;
        _live.Ticked -= OnTicked;
        _world.Changed -= OnWorldChanged;
        _situation.KillsChanged -= OnDangerChanged;
        _situation.MarksChanged -= OnDangerChanged;
        _settings.Changed -= OnSettingsChanged;
        _holesUse?.Dispose();
        _activityUse?.Dispose();
        _bridgesUse?.Dispose();
    }

    private TravelSettings SettingsOf(string character) => SettingsOf(_settings.Current, character);

    private static TravelSettings SettingsOf(AppSettings settings, string character) => settings.Travel.With(settings.Characters?.GetValueOrDefault(character)?.RouteOptions);

    private void Save(IEnumerable<JumpBridge> bridges)
    {
        SavedBridge[] saved = bridges.Save();
        ChangeSettings(s => s with { Network = saved.Length > 0 ? saved : null });
    }

    private static void SetDestination(Plan plan, SystemId system)
    {
        plan.Stops.Clear();
        plan.Stops.Add(system);
    }

    private static void AddStop(Plan plan, SystemId system)
    {
        if (plan.Stops.Count == 0 || plan.Stops[^1] != system)
        {
            plan.Stops.Add(system);
        }
    }

    private static void Clear(Plan plan)
    {
        plan.Stops.Clear();
        plan.Start = null;
    }

    // A character that has not been seen recently is not given a route.
    private ImmutableArray<string> WhoOf(bool all) => all && _live.Characters.Any(character => character.IsOnline)
        ? [.. _live.Characters.Where(character => character.IsOnline).Select(character => character.Name).Append(Key).Distinct()] : [Key];

    private void Change(ImmutableArray<string> who, Action<Plan> change)
    {
        var changed = ImmutableArray.CreateBuilder<string>();
        foreach (string character in who)
        {
            if (!_plans.TryGetValue(character, out var plan))
            {
                _plans[character] = plan = new();
            }

            // Discarding something that was only a plan does not affect the game.
            bool wasPlan = plan.Start is not null;
            change(plan);
            if (character != Nobody && !(wasPlan && plan.Stops.Count == 0))
            {
                changed.Add(character);
            }
        }

        Arrive();
        Renew();
        Planned?.Invoke(changed.ToImmutable());
    }

    private SystemId? StartOf(string character) => _plans.GetValueOrDefault(character)?.Start ?? PlaceOf(character);

    // Thera is not on the map, but routes can start there.
    private static SystemId? PlaceOf(Character? character) => character?.System ?? (character?.Place == "Thera" ? RouteFinder.Thera : null);

    /// <summary>Removes the first waypoint for every character that has reached it.</summary>
    private void Arrive()
    {
        foreach (var (character, plan) in _plans)
        {
            if (plan.Start is null && StartOf(character) is { } place)
            {
                while (plan.Stops.Count > 0 && plan.Stops[0] == place)
                {
                    plan.Stops.RemoveAt(0);
                }
            }
        }
    }

    private void OnCharactersChanged()
    {
        // Anything planned before a client was running is passed on to the first character that has one.
        if (Key != Nobody && !_plans.ContainsKey(Key) && _plans.Remove(Nobody, out var plan))
        {
            plan.Start = null;
            _plans[Key] = plan;
        }

        KnowCharacters();
        Arrive();
        Renew();
    }

    private void KnowCharacters() => _world.Know(_live.Characters.Select(character => character.Id).OfType<CharacterId>());

    private void OnTicked()
    {
        if (_openHoles > 0 && Holes.Length != _openHoles)
        {
            Renew();
        }
    }

    private void OnWorldChanged(WorldParts parts)
    {
        if (parts.HasFlag(WorldParts.Wormholes) || (parts.HasFlag(WorldParts.Activity) && _activityUse is not null))
        {
            _seenKills = null;
            Renew();
        }

        if ((parts & (WorldParts.Sovereignty | WorldParts.Affiliations)) != 0 && _bridgesUse is not null)
        {
            // Not for every bridge won or lost, but only for characters whose route changed: otherwise the game would forget what the player set there.
            var before = _plans.Keys.Where(character => character != Nobody && HasStops(character)).ToDictionary(character => character, Find);
            _usable.Clear();
            Renew();
            ImmutableArray<string> others = [.. before.Where(way => !way.Value.IsSameAs(Find(way.Key))).Select(way => way.Key)];
            if (others.Length > 0)
            {
                RouteChanged?.Invoke(others);
            }
        }
    }

    private void OnDangerChanged()
    {
        if (AnybodyTravels && (_seenKills != _situation.Kills || !_hostiles.SequenceEqual(Hostiles())))
        {
            Renew();
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        var (old, now) = (before.Travel, _settings.Current.Travel);
        var others = _plans.Keys.Append(Key).Distinct().Where(character => SettingsOf(before, character).WithoutAppearance != SettingsOf(character).WithoutAppearance).ToList();
        if (old != now || before.Layers != Layers || others.Count > 0 || before.Characters?.GetValueOrDefault(Key)?.RouteOptions != _live.SettingsOf(Key).RouteOptions
            || before.World != _settings.Current.World)
        {
            if (old.Network != now.Network)
            {
                Bridges = now.Network.Read(_map);
                _usable.Clear();
            }

            if (old.Avoided != now.Avoided)
            {
                Avoided = FindAvoided();
            }

            _seenKills = null;
            Renew();
            ImmutableArray<string> travellers = [.. others.Where(character => character != Nobody && HasStops(character))];
            if (travellers.Length > 0)
            {
                RouteChanged?.Invoke(travellers);
            }
        }
    }

    private void Renew()
    {
        if (_disposed)
        {
            return;
        }

        var plan = Current;
        bool travels = AnybodyTravels;
        Use(ref _holesUse, WorldParts.Wormholes, Layers.Holes || _plans.Keys.Where(HasStops).Select(SettingsOf).Any(s => s.Thera || s.Turnur));
        Use(ref _bridgesUse, WorldParts.Sovereignty | WorldParts.Affiliations, !Bridges.IsEmpty && (Layers.Bridges || _plans.Keys.Append(Key).Any(character => SettingsOf(character).Bridges)));
        Use(ref _activityUse, WorldParts.Activity, travels && !_situation.HasKills);
        _openHoles = Holes.Length;
        _hostiles = Hostiles();
        if (_seenKills != _situation.Kills || travels)
        {
            _seenKills = _situation.Kills;
            Dangers = RouteDangers.Create(_situation.Kills, _hostiles, _situation.HasKills ? null : _world.Activity);
        }

        // For everybody with a route, because only an earlier result can show that a bridge changed hands.
        foreach (string character in _plans.Keys.Where(HasStops))
        {
            UsableBy(character);
        }

        var route = StartOf(Key) is { } start && plan.Stops.Count > 0 ? _finder.Plan(start, plan.Stops, Rules(Key, Settings.AroundDanger)) : Route.None;
        var other = route.Jumps == 0 ? Route.None : _finder.Plan(route.Steps[0].System, plan.Stops, Rules(Key, !Settings.AroundDanger));

        // An alternative route that is no safer is not worth mentioning.
        bool isBetter = !other.IsSameAs(route) && (Settings.AroundDanger || Dangers.WeightOf(other) < Dangers.WeightOf(route));
        (Route, Other) = (route.IsSameAs(Route) ? Route : route, isBetter ? other : null);
        Changed?.Invoke();
    }

    private void Use(ref IDisposable? use, WorldParts part, bool wanted)
    {
        if (wanted != use is not null)
        {
            use?.Dispose();
            use = wanted ? _world.Use(part) : null;
        }
    }

    private ImmutableArray<TravelLink> UsableBy(string character)
    {
        if (!_usable.TryGetValue(character, out var links))
        {
            _usable[character] = links = [.. Bridges.Links(RightsOf(character))];
        }

        return links;
    }

    private RouteRules Rules(string character, bool aroundDanger)
    {
        var s = SettingsOf(character);
        return new(
            s.Mode, [.. s.Bridges ? UsableBy(character) : [], .. _world.Wormholes?.Travel(_live.Now, s.Ship, s.Thera, s.Turnur) ?? []], Avoided, aroundDanger ? Dangers : null, s.Zarzakh);
    }

    private ImmutableArray<SystemId> Hostiles() => [.. _situation.Marks.Hostiles.Where(mark => !mark.IsClear && !mark.IsGuess).Select(mark => mark.System).Distinct().OrderBy(system => system.Value)];

    private ImmutableHashSet<SystemId> FindAvoided()
    {
        var ids = (Settings.Avoided ?? []).ToHashSet();
        return ids.Count == 0 ? [] : [.. _map.Systems.Where(system => ids.Contains(system.Id.Value) || ids.Contains(system.Constellation.Value) || ids.Contains(system.Region.Value)).Select(system => system.Id)];
    }

    private sealed class Plan
    {
        public List<SystemId> Stops { get; } = [];

        public SystemId? Start { get; set; }
    }
}
