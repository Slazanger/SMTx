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
    private readonly List<SystemId> _stops = [];
    private SystemId? _place;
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
    public JumpSettings Settings => Own is { } own ? Shared with { Ship = own.Ship, Skill = own.Skill } : Shared;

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
                // It starts as what was used so far.
                var now = value ? new OwnJumps(Settings.Ship, Settings.Skill) : null;
                _settings.ChangeCharacter(pilot, s => s with { Jumps = now });
            }
        }
    }

    private JumpSettings Shared => _settings.Current.Travel?.Jumps ?? new();

    private OwnJumps? Own => Pilot is { } pilot ? _live.SettingsOf(pilot).Jumps : null;

    public JumpDrive Drive => JumpDrive.Of(Settings.Ship, Settings.Skill);

    /// <summary>Systems whose surroundings the player wants to see.</summary>
    public ImmutableArray<SystemId> Origins { get; private set; } = [];

    /// <summary>Those and the place of the active character, if that is shown.</summary>
    public ImmutableArray<SystemId> AllOrigins { get; private set; } = [];

    /// <summary>Everything in reach of any of <see cref="AllOrigins"/>, with the number of them that reach it.</summary>
    public ImmutableArray<(SystemId System, int Count)> Reach { get; private set; } = [];

    /// <summary>Where the ship is, and then where it goes.</summary>
    public ImmutableArray<SystemId> Stops => [.. _stops];

    public JumpRoute Route { get; private set; } = JumpRoute.None;

    /// <summary>How tired the pilot is before the first jump.</summary>
    public TimeSpan Tired
    {
        get;
        set
        {
            field = value;
            Plan();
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

            if ((changed.Ship, changed.Skill) != (Settings.Ship, Settings.Skill))
            {
                _settings.ChangeCharacter(Pilot!, s => s with { Jumps = new(changed.Ship, changed.Skill) });
            }
        }
        else
        {
            _routes.ChangeSettings(s => s with { Jumps = changed });
        }
    }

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

    public void AddStop(SystemId system)
    {
        if (_stops.Count == 0 || _stops[^1] != system)
        {
            _stops.Add(system);
            Plan();
        }
    }

    public void RemoveStop(int index)
    {
        if (index >= 0 && index < _stops.Count)
        {
            _stops.RemoveAt(index);
            Plan();
        }
    }

    public void MoveStop(int index, int by)
    {
        int to = index + by;
        if (index >= 0 && index < _stops.Count && to >= 0 && to < _stops.Count)
        {
            (_stops[index], _stops[to]) = (_stops[to], _stops[index]);
            Plan();
        }
    }

    public void ClearStops()
    {
        _stops.Clear();
        Plan();
    }

    /// <summary>Systems to stop in on the way instead of one that the planner chose, the nearest ones first.</summary>
    /// <param name="step">Its place in <see cref="Route"/>.</param>
    public ImmutableArray<(SystemId System, double LightYears)> Instead(int step) => step <= 0 || step >= Route.Steps.Length - 1 || Route.Steps[step].IsStop ? []
        : _planner.Between(Route.Steps[step - 1].System, Route.Steps[step + 1].System, Drive.Range, _routes.Avoided.Union(Route.Steps.Select(other => other.System)));

    /// <summary>Goes through another system than the one that the planner chose, by making it a stop.</summary>
    public void Use(SystemId system, int step)
    {
        if (step > 0 && step < Route.Steps.Length)
        {
            // Right before the stop that this jump leads to. The first of all stops is the start, which is no leg.
            _stops.Insert(Route.Steps[step].Leg + 1, system);
            Plan();
        }
    }

    public void Dispose()
    {
        _live.CharactersChanged -= OnCharactersChanged;
        _settings.Changed -= OnSettingsChanged;
    }

    private void Plan()
    {
        Route = _stops.Count == 0 ? JumpRoute.None : _planner.Plan(_stops[0], _stops.Skip(1), Drive, _routes.Avoided, new JumpFatigue(TimeSpan.Zero, Tired));
        Changed?.Invoke();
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
        if (!Renew() && moved && Settings.ShowRange)
        {
            FindReach();
            Changed?.Invoke();
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (!Renew() && before.Travel?.Avoided != _settings.Current.Travel?.Avoided)
        {
            FindReach();
            Plan();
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

        bool isOther = now.Settings != _used.Settings;
        _used = now;
        FindReach();
        if (isOther)
        {
            Plan();
        }
        else
        {
            Changed?.Invoke(); // only the name
        }

        return true;
    }
}
