using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>What the player's ship with a jump drive reaches, and the way it takes. It outlives the shell. Use it on the UI thread.</summary>
public sealed class JumpService : IDisposable
{
    private readonly MapData _map;
    private readonly LiveData _live;
    private readonly RouteService _routes;
    private readonly SettingsService _settings;
    private readonly JumpPlanner _planner;
    private SystemId? _place;
    private ImmutableArray<SystemId> _waiting = [];
    private (string? Pilot, bool HasSeveral, JumpSettings Settings) _used;

    public JumpService(MapData map, LiveData live, RouteService routes, SettingsService settings)
    {
        (_map, _live, _routes, _settings, _planner) = (map, live, routes, settings, new JumpPlanner(map));
        live.CharactersChanged += OnCharactersChanged;
        settings.Changed += OnSettingsChanged;
        _place = live.ActiveCharacter?.System;
        _used = (Pilot, HasSeveral, Settings);
        FindReach();
    }

    public event Action? Changed;

    /// <summary>What is used now: the ship and the skill of the active character if they have their own, or else what everybody shares.</summary>
    public JumpSettings Settings => Own is { } own ? Shared with { Ship = own.Ship, Skill = own.Skill, Fuel = own.Fuel } : Shared;

    /// <summary>The active character, who jumps. Null for nobody.</summary>
    public string? Pilot => _live.ActiveCharacter?.Name;

    /// <summary>There are several characters, so it matters who jumps.</summary>
    public bool HasSeveral => _live.Characters.Length > 1;

    /// <summary>The active character has a ship and a skill of their own.</summary>
    public bool HasOwn
    {
        get => Own is not null;
        set
        {
            if (value != HasOwn && Pilot is { } pilot)
            {
                // At first it is what was used so far.
                var used = new OwnJumps(Settings.Ship, Settings.Skill, Settings.Fuel);
                _settings.ChangeCharacter(pilot, s => s.WithOwnJumps(value, used));
            }
        }
    }

    private JumpSettings Shared => _settings.Current.Travel?.Jumps ?? new();

    private OwnJumps? Own => Pilot is { } pilot ? _live.SettingsOf(pilot).Jumps : null;

    public JumpDrive Drive => JumpDrive.Of(Settings.Ship, Settings.Skill);

    public JumpFuel Fuel => Settings.Fuel ?? new();

    /// <summary>How many isotopes <see cref="Route"/> takes. Null for jump bridges.</summary>
    public long? Isotopes => Fuel.For(Route, Settings.Ship);

    /// <summary>Systems whose surroundings the player wants to see.</summary>
    public ImmutableArray<SystemId> Origins { get; private set; } = [];

    /// <summary>Those and the place of the active character, if that is shown.</summary>
    public ImmutableArray<SystemId> AllOrigins { get; private set; } = [];

    /// <summary>Everything in reach of any of <see cref="AllOrigins"/>, with the number of them that reach it.</summary>
    public ImmutableArray<(SystemId System, int Count)> Reach { get; private set; } = [];

    /// <summary>Where the ship is. Another one starts a new plan, which keeps the waypoints.</summary>
    public SystemId? Start { get; private set; }

    /// <summary>Where it goes. Another one starts a new plan, which keeps the waypoints.</summary>
    public SystemId? End { get; private set; }

    /// <summary>The ends and the stops that the player chose. Null until both ends are known.</summary>
    public JumpPlan? Plan { get; private set; }

    /// <summary>Where else the player wants to go before <see cref="End"/>, in order. They can be there before the ends are.</summary>
    public ImmutableArray<SystemId> Waypoints => Plan is null ? _waiting : [.. Plan.Waypoints];

    public JumpRoute Route { get; private set; } = JumpRoute.None;

    /// <summary>The step of <see cref="Route"/> that the player looks for another system for. Null for none.</summary>
    public int? Open { get; private set; }

    /// <summary>What there is for that step, the shortest way first.</summary>
    public ImmutableArray<SystemId> Others { get; private set; } = [];

    /// <summary>How tired the pilot is before the first jump.</summary>
    public TimeSpan Tired
    {
        get;
        set
        {
            field = value;
            FindWay();
        }
    }

    /// <summary>Changes the ship and the skill of whoever they belong to now, and the rest for everybody.</summary>
    public void Change(JumpSettings changed)
    {
        if (HasOwn)
        {
            if (changed.ShowRange != Shared.ShowRange)
            {
                _routes.ChangeSettings(s => s with { Jumps = Shared with { ShowRange = changed.ShowRange } });
            }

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

    /// <summary>Where the active character is, if that is known.</summary>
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

    /// <summary>Starts in a system, which can be one that no ship can jump into.</summary>
    public void SetStart(SystemId? system)
    {
        if (system != Start)
        {
            SetEnds(system, End, Waypoints);
        }
    }

    /// <summary>Goes to a system, from where the active character is if nothing else was chosen.</summary>
    public void SetEnd(SystemId? system)
    {
        if (system != End)
        {
            SetEnds(Start ?? (system is null || system == _place ? null : _place), system, Waypoints);
        }
    }

    /// <summary>The way back, with the waypoints in the other order.</summary>
    public void Swap() => SetEnds(End, Start, [.. Waypoints.Reverse()]);

    public void Clear() => SetEnds(null, null, []);

    /// <summary>Also goes to a system, after the other waypoints.</summary>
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

    /// <param name="index">Which of <see cref="Waypoints"/>.</param>
    /// <param name="by">-1 for one place earlier, 1 for one later.</param>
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

    /// <summary>Finds everything again except for what the player chose.</summary>
    public void Again()
    {
        Plan = Plan?.Loose();
        FindWay();
    }

    /// <summary>Systems to stop in on the way instead of one that is there now, those with the shortest way first. None for a waypoint.</summary>
    /// <param name="step">Its place in <see cref="Route"/>.</param>
    public ImmutableArray<SystemId> Instead(int step) => step <= 0 || step >= Route.Steps.Length - 1 || IsWaypoint(step) ? []
        : [.. _planner.Between(Route.Steps[step - 1].System, Route.Steps[step + 1].System, Drive.Range, _routes.Avoided.Union(Route.Steps.Select(other => other.System))).Select(other => other.System)];

    /// <summary>Shows the other systems for a step on the map, or for none.</summary>
    public void Look(int? step)
    {
        if (step != Open)
        {
            Open = step;
            FindOthers();
            Changed?.Invoke();
        }
    }

    /// <summary>The player chose to stop here on the way, so the planner keeps it.</summary>
    public bool IsPicked(int step) => Plan?.PickAt(Route.Steps[step]) is { } pick && !Plan.Picks[pick].IsWaypoint;

    /// <summary>The player wants to go here.</summary>
    public bool IsWaypoint(int step) => Plan?.PickAt(Route.Steps[step]) is { } pick && Plan.Picks[pick].IsWaypoint;

    /// <summary>Stops in another system than the one that is there now, and plans the way from there on again.</summary>
    public void Use(SystemId system, int step) => Change(plan => plan.Use(Route, step, system));

    /// <summary>Leaves the system of a step to the planner again.</summary>
    public void Release(int step) => Change(plan => plan.PickAt(Route.Steps[step]) is { } pick ? plan.Without(pick) : plan);

    /// <summary>Leaves all of them to the planner again, except for the waypoints.</summary>
    public void ReleaseAll() => Change(plan => plan.OnlyWaypoints());

    /// <summary>Goes through a system: instead of the one the player looks for another for if it can take its place, or else as a waypoint where that is the shortest detour.</summary>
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
        FindWay();
    }

    // Every step can have another number afterwards, so nobody looks at one any more.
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
            FindWay();
        }
    }

    private void FindWay()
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
        AllOrigins = [.. Settings.ShowRange && _place is { } place && !Origins.Contains(place) ? Origins.Add(place) : Origins];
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
        if (!Renew() && before.Travel?.Avoided != _settings.Current.Travel?.Avoided)
        {
            Plan = Plan?.Loose();
            FindReach();
            FindWay();
        }
    }

    /// <summary>Works everything out again if somebody else jumps now, or with something else.</summary>
    private bool Renew()
    {
        var now = (Pilot, HasSeveral, Settings);
        if (now == _used)
        {
            return false;
        }

        // Fuel changes no way.
        bool isOther = now.Settings with { Fuel = null } != _used.Settings with { Fuel = null };
        _used = now;
        FindReach();
        if (isOther)
        {
            Plan = Plan?.Loose();
            FindWay();
        }
        else
        {
            Changed?.Invoke(); // only the name or the fuel
        }

        return true;
    }
}
