using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>
/// Where each of the player's characters wants to go, and the way for the active one. It outlives the shell. Use it on the UI thread. The stops are forgotten when
/// the app closes.
/// </summary>
public sealed class RouteService : IDisposable
{
    /// <summary>Whoever plans without any character.</summary>
    private const string Nobody = "";

    private readonly MapData _map;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly SettingsService _settings;
    private readonly RouteFinder _finder;
    private readonly Dictionary<string, Plan> _plans = [];
    private IDisposable? _holesUse, _activityUse;
    private KillPicture? _seenKills;
    private ImmutableArray<SystemId> _hostiles = [];
    private int _openHoles;
    private bool _disposed;

    public RouteService(MapData map, LiveData live, WorldData world, Situation situation, SettingsService settings)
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
        Renew();
    }

    /// <summary>The route, what is dangerous on it, the bridges or the wormholes are others.</summary>
    public event Action? Changed;

    /// <summary>The player changed where these characters go. Not raised when only the way there changes.</summary>
    public event Action<ImmutableArray<string>>? Planned;

    /// <summary>The player chose other ways to travel, such as without a jump bridge, for these characters.</summary>
    public event Action<ImmutableArray<string>>? WayChanged;

    /// <summary>The way for the active character.</summary>
    public Route Route { get; private set; } = Route.None;

    /// <summary>The way with less danger, or the shorter one if the player goes around dangers. Null if there is no other.</summary>
    public Route? Other { get; private set; }

    public RouteDangers Dangers { get; private set; } = RouteDangers.None;

    public ImmutableArray<JumpBridge> Bridges { get; private set; }

    /// <summary>Every system that the player avoids, by itself or with everything around it.</summary>
    public ImmutableHashSet<SystemId> Avoided { get; private set; }

    /// <summary>Wormholes that are still open.</summary>
    public ImmutableArray<WormholeLink> Holes => _world.Wormholes is { } list ? [.. list.Links.Where(link => link.Expires > _live.Now)] : [];

    public ImmutableArray<SystemId> Stops => [.. Current.Stops];

    /// <summary>The player chose where the route starts. Otherwise it is where the active character is.</summary>
    public bool HasOwnStart => Current.Start is not null;

    public SystemId? Start => StartOf(Key);

    /// <summary>Whose route this is. Null for nobody's.</summary>
    public string? Traveller => Key == Nobody ? null : Key;

    public TravelSettings Settings => _settings.Current.Travel ?? new();

    private string Key => _live.ActiveCharacter?.Name ?? Nobody;

    /// <summary>Every character's route can be seen in an overlay, so dangers have to be known for all of them.</summary>
    private bool AnybodyTravels => _plans.Values.Any(plan => plan.Stops.Count > 0);

    private Plan Current => _plans.GetValueOrDefault(Key) ?? new();

    /// <param name="all">For every character, and not only the active one.</param>
    public void SetDestination(SystemId system, bool all = false) => Change(WhoOf(all), plan => SetDestination(plan, system));

    public void AddStop(SystemId system, bool all = false) => Change(WhoOf(all), plan => AddStop(plan, system));

    /// <summary>For one character, active or not.</summary>
    public void SetDestination(SystemId system, string character) => Change([character], plan => SetDestination(plan, system));

    public void AddStop(SystemId system, string character) => Change([character], plan => AddStop(plan, system));

    public void Clear(string character) => Change([character], Clear);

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

    /// <summary>Starts the route somewhere else than where the character is. Null goes back to that.</summary>
    public void StartAt(SystemId? system) => Change([Key], plan => plan.Start = system);

    public void Clear(bool all = false) => Change(WhoOf(all), Clear);

    /// <summary>The way of any character.</summary>
    public Route Find(string character) => StartOf(character) is { } start && _plans.GetValueOrDefault(character) is { Stops.Count: > 0 } plan
        ? _finder.Plan(start, plan.Stops, Rules(Settings.AroundDanger))
        : Route.None;

    public bool HasStops(string character) => _plans.GetValueOrDefault(character)?.Stops.Count > 0;

    /// <summary>The way starts somewhere else than where the character is, so it is only a plan.</summary>
    public bool IsOnlyPlan(string character) => _plans.GetValueOrDefault(character)?.Start is not null;

    /// <summary>Where the character is.</summary>
    public SystemId? PlaceOf(string character) => PlaceOf(_live.Characters.FirstOrDefault(other => other.Name == character));

    public bool IsAvoided(int id) => Settings.Avoided?.Contains(id) == true;

    /// <param name="id">Of a system, a constellation or a region.</param>
    public void Avoid(int id, bool avoid)
    {
        if (avoid != IsAvoided(id))
        {
            ChangeSettings(s => s with { Avoided = avoid ? [.. s.Avoided ?? [], id] : [.. (s.Avoided ?? []).Where(other => other != id)] });
        }
    }

    /// <summary>Takes over jump bridges from wherever they are known.</summary>
    /// <returns>How many are new or say more than before.</returns>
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

    public void ChangeSettings(Func<TravelSettings, TravelSettings> change) => _settings.Change(s => s with { Travel = change(s.Travel ?? new()) });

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
    }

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

    // A character that nobody saw lately does not go anywhere.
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

            // Giving up what was only a plan is no news for the game.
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

    /// <summary>Takes off the first stop of everybody who is there.</summary>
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
        // What was planned before a client ran goes over to the first character that does.
        if (Key != Nobody && !_plans.ContainsKey(Key) && _plans.Remove(Nobody, out var plan))
        {
            plan.Start = null;
            _plans[Key] = plan;
        }

        Arrive();
        Renew();
    }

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
        var old = before.Travel ?? new();
        if (old != Settings || (before.World ?? new()) != (_settings.Current.World ?? new()))
        {
            if (old.Network != Settings.Network)
            {
                Bridges = Settings.Network.Read(_map);
            }

            if (old.Avoided != Settings.Avoided)
            {
                Avoided = FindAvoided();
            }

            _seenKills = null;
            Renew();
            if (old.Way != Settings.Way)
            {
                WayChanged?.Invoke([.. _plans.Keys.Where(character => character != Nobody && HasStops(character))]);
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
        Use(ref _holesUse, WorldParts.Wormholes, Settings.ShowHoles || (travels && (Settings.Thera || Settings.Turnur)));
        Use(ref _activityUse, WorldParts.Activity, travels && !_situation.HasKills);
        _openHoles = Holes.Length;
        _hostiles = Hostiles();
        if (_seenKills != _situation.Kills || travels)
        {
            _seenKills = _situation.Kills;
            Dangers = RouteDangers.Create(_situation.Kills, _hostiles, _situation.HasKills ? null : _world.Activity);
        }

        var route = StartOf(Key) is { } start && plan.Stops.Count > 0 ? _finder.Plan(start, plan.Stops, Rules(Settings.AroundDanger)) : Route.None;
        var other = route.Jumps == 0 ? Route.None : _finder.Plan(route.Steps[0].System, plan.Stops, Rules(!Settings.AroundDanger));

        // Another way that is no safer is no news.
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

    private RouteRules Rules(bool aroundDanger) => new(
        Settings.Mode, [.. Settings.Bridges ? Bridges.Links() : [], .. _world.Wormholes?.Travel(_live.Now, Settings.Ship, Settings.Thera, Settings.Turnur) ?? []], Avoided,
        aroundDanger ? Dangers : null, Settings.Zarzakh);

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
