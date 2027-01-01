using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>The jump range of the player's ship, and its jump route. It outlives the shell. Use it on the UI thread.</summary>
public sealed class JumpService : IDisposable
{
    private readonly MapData _map;
    private readonly LiveData _live;
    private readonly RouteService _routes;
    private readonly SettingsService _settings;
    private readonly JumpPlanner _planner;
    private SystemId? _place;
    private ImmutableArray<SystemId> _waiting = [];
    private (string? Pilot, bool HasSeveral, JumpSettings Settings, bool ShowsRange) _used;

    public JumpService(MapData map, LiveData live, RouteService routes, SettingsService settings)
    {
        (_map, _live, _routes, _settings, _planner) = (map, live, routes, settings, new JumpPlanner(map));
        live.CharactersChanged += OnCharactersChanged;
        settings.Changed += OnSettingsChanged;
        _place = live.ActiveCharacter?.System;
        _used = (Pilot, HasSeveral, Settings, ShowsRange);
        FindReach();
    }

    public event Action? Changed;

    /// <summary>The settings in use: the active character's own ship and skill if they have them, or otherwise the shared ones.</summary>
    public JumpSettings Settings => Own is { } own ? Shared with { Ship = own.Ship, Skill = own.Skill, Fuel = own.Fuel } : Shared;

    /// <summary>The active character, who is making the jump. Null if there is none.</summary>
    public string? Pilot => _live.ActiveCharacter?.Name;

    /// <summary>There are several characters, so it matters who is jumping.</summary>
    public bool HasSeveral => _live.Characters.Length > 1;

    /// <summary>The active character has their own ship and skill.</summary>
    public bool HasOwn
    {
        get => Own is not null;
        set
        {
            if (value != HasOwn && Pilot is { } pilot)
            {
                // Start with the settings used so far.
                var used = new OwnJumps(Settings.Ship, Settings.Skill, Settings.Fuel);
                _settings.ChangeCharacter(pilot, s => s.WithOwnJumps(value, used));
            }
        }
    }

    private JumpSettings Shared => _settings.Current.Travel.Jumps;

    /// <summary>The maps show the ship's jump range from the active character's location.</summary>
    public bool ShowsRange => _settings.Current.Layers.Range;

    private OwnJumps? Own => Pilot is { } pilot ? _live.SettingsOf(pilot).Jumps : null;

    public JumpDrive Drive => JumpDrive.Of(Settings.Ship, Settings.Skill);

    public JumpFuel Fuel => Settings.Fuel ?? new();

    /// <summary>How many isotopes <see cref="Route"/> needs. Null for jump bridges.</summary>
    public long? Isotopes => Fuel.For(Route, Settings.Ship);

    /// <summary>Systems that the player wants to see the jump range from.</summary>
    public ImmutableArray<SystemId> Origins { get; private set; } = [];

    /// <summary>The same systems plus the active character's location, if that is shown.</summary>
    public ImmutableArray<SystemId> AllOrigins { get; private set; } = [];

    /// <summary>Every system within range of any of <see cref="AllOrigins"/>, with the number of origins it can be reached from.</summary>
    public ImmutableArray<(SystemId System, int Count)> Reach { get; private set; } = [];

    /// <summary>The ship's starting system. Changing it starts a new plan, which keeps the waypoints.</summary>
    public SystemId? Start { get; private set; }

    /// <summary>The destination. Changing it starts a new plan, which keeps the waypoints.</summary>
    public SystemId? End { get; private set; }

    /// <summary>The start and destination, and the systems chosen by the player in between. Null until both ends are known.</summary>
    public JumpPlan? Plan { get; private set; }

    /// <summary>The waypoints before <see cref="End"/>, in order. They can be added before the start and destination are known.</summary>
    public ImmutableArray<SystemId> Waypoints => Plan is null ? _waiting : [.. Plan.Waypoints];

    public JumpRoute Route { get; private set; } = JumpRoute.None;

    /// <summary>The step of <see cref="Route"/> that the player is looking for an alternative to. Null for none.</summary>
    public int? Open { get; private set; }

    /// <summary>The alternatives for that step, shortest route first.</summary>
    public ImmutableArray<SystemId> Others { get; private set; } = [];

    /// <summary>The pilot's fatigue before the first jump.</summary>
    public TimeSpan Tired
    {
        get;
        set
        {
            field = value;
            FindRoute();
        }
    }

    /// <summary>Changes the ship and skill in use, whether they are the character's own or shared.</summary>
    public void Change(JumpSettings changed)
    {
        if (HasOwn)
        {
            if ((changed.Ship, changed.Skill, changed.Fuel) != (Settings.Ship, Settings.Skill, Settings.Fuel))
            {
                _settings.ChangeCharacter(Pilot!, s => s with { Jumps = new(changed.Ship, changed.Skill, changed.Fuel) });
            }
        }
        else
        {
            _routes.ChangeSettings(s => s with { Jumps = changed });
        }
    }

    /// <summary>The active character's location, if known.</summary>
    public SystemId? Place => _place;

    public bool CanJumpInto(SystemId system) => _map.Find(system) is { } found && _planner.CanJumpInto(found);

    public double Distance(SystemId a, SystemId b) => _planner.Distance(a, b);

    public void ShowFrom(SystemId system, bool show)
    {
        Origins = show ? Origins.Contains(system) ? Origins : Origins.Add(system) : Origins.Remove(system);
        FindReach();
        Changed?.Invoke();
    }

    public void ClearOrigins()
    {
        Origins = [];
        FindReach();
        Changed?.Invoke();
    }

    /// <summary>Sets the starting system, which can be one that no ship can jump into.</summary>
    public void SetStart(SystemId? system)
    {
        if (system != Start)
        {
            SetEnds(system, End, Waypoints);
        }
    }

    /// <summary>Sets the destination. The route starts at the active character's location if no other start was chosen.</summary>
    public void SetEnd(SystemId? system)
    {
        if (system != End)
        {
            SetEnds(Start ?? (system is null || system == _place ? null : _place), system, Waypoints);
        }
    }

    /// <summary>Reverses the route, including the order of the waypoints.</summary>
    public void Swap() => SetEnds(End, Start, [.. Waypoints.Reverse()]);

    public void Clear() => SetEnds(null, null, []);

    /// <summary>Adds a system after the other waypoints.</summary>
    public void AddWaypoint(SystemId system)
    {
        if (Plan is not null)
        {
            ChangeWaypoints(plan => plan.Add(system));
        }
        else if (system != Start && system != End && !_waiting.Contains(system))
        {
            _waiting = _waiting.Add(system);
            Changed?.Invoke();
        }
    }

    /// <param name="index">The position in <see cref="Waypoints"/>.</param>
    /// <param name="by">-1 to move it one place earlier, 1 for one place later.</param>
    public void MoveWaypoint(int index, int by)
    {
        var moved = Waypoints.RemoveAt(index).Insert(index + by, Waypoints[index]);
        if (Plan is not null)
        {
            ChangeWaypoints(plan => plan.Via(moved));
        }
        else
        {
            _waiting = moved;
            Changed?.Invoke();
        }
    }

    public void RemoveWaypoint(SystemId system)
    {
        if (Plan is not null)
        {
            ChangeWaypoints(plan => plan.Picks.ToList().FindIndex(pick => pick.IsWaypoint && pick.System == system) is >= 0 and var at ? plan.Without(at) : plan);
        }
        else
        {
            _waiting = _waiting.Remove(system);
            Changed?.Invoke();
        }
    }

    /// <summary>Plans everything again except for the player's own choices.</summary>
    public void Again()
    {
        Plan = Plan?.KeepOnlyPicks();
        FindRoute();
    }

    /// <summary>Alternatives to a midpoint on the route, shortest route first. None for a waypoint.</summary>
    /// <param name="step">Its position in <see cref="Route"/>.</param>
    public ImmutableArray<SystemId> Instead(int step) => step <= 0 || step >= Route.Steps.Length - 1 || IsWaypoint(step) ? []
        : [.. _planner.Between(Route.Steps[step - 1].System, Route.Steps[step + 1].System, Drive.Range, _routes.Avoided.Union(Route.Steps.Select(other => other.System))).Select(other => other.System)];

    /// <summary>Shows the alternatives for a step on the map. Null shows none.</summary>
    public void Look(int? step)
    {
        if (step != Open)
        {
            Open = step;
            FindOthers();
            Changed?.Invoke();
        }
    }

    /// <summary>The player chose this midpoint, so the planner keeps it.</summary>
    public bool IsPicked(int step) => Plan?.PickAt(Route.Steps[step]) is { } pick && !Plan.Picks[pick].IsWaypoint;

    /// <summary>The player added this system as a waypoint.</summary>
    public bool IsWaypoint(int step) => Plan?.PickAt(Route.Steps[step]) is { } pick && Plan.Picks[pick].IsWaypoint;

    /// <summary>Replaces a step with another system, and plans the route again from there.</summary>
    public void Use(SystemId system, int step) => Change(plan => plan.Use(Route, step, system));

    /// <summary>Lets the planner choose the system for a step again.</summary>
    public void Release(int step) => Change(plan => plan.PickAt(Route.Steps[step]) is { } pick ? plan.Without(pick) : plan);

    /// <summary>Lets the planner choose all systems again, except for the waypoints.</summary>
    public void ReleaseAll() => Change(plan => plan.OnlyWaypoints());

    /// <summary>Routes through a system: in place of the step the player is looking for an alternative to, if it fits there, or otherwise as a waypoint where the detour is shortest.</summary>
    public void Through(SystemId system)
    {
        if (Open is { } step && Others.Contains(system))
        {
            Use(system, step);
        }
        else
        {
            ChangeWaypoints(plan => plan.Through(Route, system, _planner));
        }
    }

    public void Dispose()
    {
        _live.CharactersChanged -= OnCharactersChanged;
        _settings.Changed -= OnSettingsChanged;
    }

    private void SetEnds(SystemId? start, SystemId? end, ImmutableArray<SystemId> waypoints)
    {
        _waiting = [.. waypoints.Where(system => system != start && system != end)];
        (Start, End, Open) = (start, end, null);
        Plan = start is { } from && end is { } to ? new JumpPlan(from, to).Via(_waiting) : null;
        FindRoute();
    }

    // Every step may have a different number afterwards, so the open step is closed.
    private void ChangeWaypoints(Func<JumpPlan, JumpPlan> change)
    {
        Change(plan =>
        {
            var now = change(plan);
            Open = now == plan ? Open : null;
            return now;
        });
    }

    private void Change(Func<JumpPlan, JumpPlan> change)
    {
        if (Plan is { } before && change(before) is var now && now != before)
        {
            Plan = now;
            FindRoute();
        }
    }

    private void FindRoute()
    {
        Route = Plan is null ? JumpRoute.None : _planner.Plan(Plan, Drive, _routes.Avoided, new JumpFatigue(TimeSpan.Zero, Tired));
        FindOthers();
        Changed?.Invoke();
    }

    private void FindOthers()
    {
        Others = Open is { } step ? Instead(step) : [];
        if (Others.IsEmpty)
        {
            Open = null;
        }
    }

    private void FindReach()
    {
        AllOrigins = [.. ShowsRange && _place is { } place && !Origins.Contains(place) ? Origins.Add(place) : Origins];
        Reach = [.. AllOrigins.SelectMany(origin => _planner.Within(origin, Drive.Range)).GroupBy(found => found.System).Select(group => (group.Key, group.Count())).OrderBy(found => found.Item1.Value)];
    }

    private void OnCharactersChanged()
    {
        var place = _live.ActiveCharacter?.System;
        bool moved = place != _place;
        _place = place;
        if (!Renew() && moved)
        {
            FindReach();
            Changed?.Invoke();
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (!Renew() && before.Travel.Avoided != _settings.Current.Travel.Avoided)
        {
            Plan = Plan?.KeepOnlyPicks();
            FindReach();
            FindRoute();
        }
    }

    /// <summary>Works everything out again if the character or the ship has changed.</summary>
    private bool Renew()
    {
        var now = (Pilot, HasSeveral, Settings, ShowsRange);
        if (now == _used)
        {
            return false;
        }

        // Fuel does not affect the route.
        bool isOther = now.Settings with { Fuel = null } != _used.Settings with { Fuel = null };
        _used = now;
        FindReach();
        if (isOther)
        {
            Plan = Plan?.KeepOnlyPicks();
            FindRoute();
        }
        else
        {
            Changed?.Invoke(); // only the name, the fuel or what is shown has changed
        }

        return true;
    }
}
