using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Details;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>A step on the jump route: the start, a system in between, or the destination.</summary>
/// <param name="end">Whether the route ends there. The last step of an incomplete route is not its end.</param>
/// <param name="others">Alternative systems for this step.</param>
public sealed class JumpItem(JumpService jumps, Navigation navigation, int number, bool end, JumpStep step, SystemLook look, IRelayCommand show, IRelayCommand copy, IReadOnlyList<SystemId> others, Func<SystemId, AlternativeMidpoint> make)
    : ObservableObject
{
    public SystemLook Look => look;

    /// <summary>The number of jumps to get there.</summary>
    public string Number { get; } = number.ToString(Strings.Culture);

    public bool IsStart => number == 0;

    public bool IsEnd => end;

    /// <summary>Neither the start nor the destination, so it has a number.</summary>
    public bool IsMid => !IsStart && !end;

    public bool IsLast { get; } = number == jumps.Route.Steps.Length - 1;

    /// <summary>The player chose this system over the alternatives.</summary>
    public bool IsPicked { get; } = jumps.IsPicked(number);

    /// <summary>The player added this system as a waypoint.</summary>
    public bool IsWaypoint { get; } = jumps.IsWaypoint(number);

    /// <summary>The player chose this system in some way.</summary>
    public bool IsChosen => IsPicked || IsWaypoint;

    /// <summary>What is special about this step. Null for a system chosen by the planner.</summary>
    public string? Badge => Kind?.ToUpper(Strings.Culture);

    /// <summary>The distance of the jump to this system.</summary>
    public string? Distance { get; } = number == 0 ? null : TravelText.LightYears(step.LightYears);

    /// <summary>How long the drive needs before that jump. Null for the start.</summary>
    public string? Wait { get; } = number == 0 ? null : TravelText.Time(step.Wait);

    /// <summary>The pilot's fatigue right after the jump. Null for the start.</summary>
    public string? Fatigue { get; } = number == 0 ? null : TravelText.Time(step.Tired.Fatigue);

    /// <summary>The text for screen readers.</summary>
    public string Text => string.Join(", ", new[]
    {
        IsStart ? null : Number, look.ToString(), Kind, Distance,
        IsStart ? null : $"{Strings.JumpWaitLabel}: {Wait}", IsStart ? null : $"{Strings.JumpFatigueLabel}: {Fatigue}",
    }.OfType<string>());

    /// <summary>It is selected on the map.</summary>
    public bool IsSelected => navigation.Selected == step.System;

    public IRelayCommand Show => show;

    public IRelayCommand Copy => copy;

    public IRelayCommand Release { get; } = new RelayCommand(() => jumps.Release(number));

    public IRelayCommand Remove { get; } = new RelayCommand(() => jumps.RemoveWaypoint(step.System));

    public IRelayCommand Change => field ??= new RelayCommand(() => IsOpen = true);

    public IRelayCommand Close => field ??= new RelayCommand(() => IsOpen = false);

    public bool HasOthers => others.Count > 0;

    public string ChangeText => Strings.Format(Strings.JumpChangeStopNamed, look.Name);

    public string OthersText => Strings.Format(Strings.JumpAlternatives, others.Count);

    /// <summary>The player is looking at the alternatives. Only one step at a time, because a map shows them too.</summary>
    public bool IsOpen
    {
        get => jumps.Open == number;
        set
        {
            if (value != IsOpen)
            {
                jumps.Look(value ? number : null);
            }
        }
    }

    /// <summary>Only created when the player looks at them: there can be hundreds for every step.</summary>
    public IReadOnlyList<AlternativeMidpoint> Others => IsOpen ? field ??= [.. others.Select(make)] : [];

    private string? Kind => IsStart ? Strings.JumpStart : end ? Strings.JumpDestination : IsWaypoint ? Strings.Waypoint : IsPicked ? Strings.JumpManual : null;

    internal void NotifyAllChanged() => OnPropertyChanged(string.Empty);

    internal void NotifySelectedChanged() => OnPropertyChanged(nameof(IsSelected));
}

/// <param name="Distance">The distance of the jump to it and the next one.</param>
public sealed record AlternativeMidpoint(SystemLook Look, string Distance, IRelayCommand Use)
{
    /// <summary>The text for screen readers.</summary>
    public override string ToString() => $"{Look}, {Distance}";
}

/// <summary>A ship's jump range, its jump route to a more distant system, and the beacons it can jump to.</summary>
public sealed partial class JumpsViewModel : PanelViewModel
{
    public const string PanelId = "jumps";

    private readonly TravelService _travel;
    private readonly JumpService _jumps;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SystemActions _actions;
    private readonly SystemNames _names;
    private (JumpRoute Route, JumpFuel Fuel)? _shown;

    public JumpsViewModel(string id, TravelService travel, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_travel, _jumps, _maps, _navigation, _actions, _names) = (travel, travel.Jumps, maps, navigation, actions, new SystemNames(maps.Data));
        From = new SystemEntry(maps, navigation, Strings.JumpFrom, () => _jumps.Start, _jumps.SetStart);
        To = new SystemEntry(maps, navigation, Strings.JumpTo, () => _jumps.End, _jumps.SetEnd);
        Next = new SystemEntry(maps, navigation, Strings.AddWaypoint, () => null, system =>
        {
            if (system is { } waypoint)
            {
                _jumps.AddWaypoint(waypoint);
            }
        });
        _jumps.Changed += Refresh;
        travel.Routes.Changed += OnRoutesChanged;
        navigation.SelectionChanged += OnSelectionChanged;
        maps.Replaced += OnReplaced;
        OnDispose(() =>
        {
            _jumps.Changed -= Refresh;
            travel.Routes.Changed -= OnRoutesChanged;
            navigation.SelectionChanged -= OnSelectionChanged;
            maps.Replaced -= OnReplaced;
        });
        BeaconText = string.Join('\n', travel.Beacons.Select(system => maps.Data[system].Name.English));
        Refresh();
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelJumps, Icons.Jumps, id => new JumpsViewModel(id, app.Travel, app.Maps, app.Navigation, actions));

    public IReadOnlyList<Choice<JumpClass>> Ships { get; } = TravelText.Ships;

    public Choice<JumpClass>? Ship
    {
        get => Ships.First(choice => choice.Value == Settings.Ship);
        set
        {
            if (value is not null)
            {
                Change(Settings with { Ship = value.Value });
            }
        }
    }

    public IReadOnlyList<Choice<int>> Levels { get; } = [.. Enumerable.Range(0, JumpDrive.BestSkill + 1).Select(level => new Choice<int>(level, Strings.Format(Strings.JumpLevel, level)))];

    /// <summary><see cref="Skill"/> as one of <see cref="Levels"/>.</summary>
    public Choice<int>? Level
    {
        get => Levels[Settings.Skill];
        set
        {
            if (value is not null)
            {
                Skill = value.Value;
            }
        }
    }

    public decimal? Skill
    {
        get => Settings.Skill;
        set
        {
            if (value is { } skill)
            {
                Change(Settings with { Skill = (int)Math.Clamp(skill, 0, JumpDrive.BestSkill) });
            }
        }
    }

    /// <summary>The ship uses isotopes. Jump bridges do not.</summary>
    public bool HasFuel => Settings.Ship != JumpClass.Ansiblex;

    public bool IsIndustrial => Settings.Ship == JumpClass.Industrial;

    public bool IsFreighter => IsIndustrial && Fuel.Industrial != IndustrialShip.Rorqual;

    public IReadOnlyList<Choice<IndustrialShip>> Industrials { get; } = TravelText.Industrials;

    /// <summary>Which jump freighter it is, or the Rorqual. They use different amounts of fuel.</summary>
    public Choice<IndustrialShip>? Industrial
    {
        get => Industrials.First(choice => choice.Value == Fuel.Industrial);
        set
        {
            if (value is not null)
            {
                Change(Settings with { Fuel = Fuel with { Industrial = value.Value } });
            }
        }
    }

    public IReadOnlyList<Choice<int>> ConservationLevels { get; } = [.. Enumerable.Range(0, JumpDrive.BestSkill + 1).Select(level => new Choice<int>(level, Strings.Format(Strings.JumpFuelLevel, level)))];

    public Choice<int>? Conservation
    {
        get => ConservationLevels[Math.Clamp(Fuel.Conservation, 0, JumpDrive.BestSkill)];
        set
        {
            if (value is not null)
            {
                Change(Settings with { Fuel = Fuel with { Conservation = value.Value } });
            }
        }
    }

    /// <summary>Nobody can fly a jump freighter without the first level of the skill.</summary>
    public IReadOnlyList<Choice<int>> FreighterLevels { get; } = [.. Enumerable.Range(1, JumpDrive.BestSkill).Select(level => new Choice<int>(level, Strings.Format(Strings.JumpFreighterLevel, level)))];

    public Choice<int>? Freighters
    {
        get => FreighterLevels[Math.Clamp(Fuel.Freighters, 1, JumpDrive.BestSkill) - 1];
        set
        {
            if (value is not null)
            {
                Change(Settings with { Fuel = Fuel with { Freighters = value.Value } });
            }
        }
    }

    public static decimal MaxFatigue => 300;

    /// <summary>The pilot's fatigue before the first jump, in minutes. A number box gives null while it is empty.</summary>
    public decimal? Tired
    {
        get => (decimal)_jumps.Tired.TotalMinutes;
        set
        {
            if (value is { } minutes)
            {
                _jumps.Tired = TimeSpan.FromMinutes((double)Math.Clamp(minutes, 0, MaxFatigue));
            }
        }
    }

    /// <summary>Whether the active character has their own ship and skill. If so, the boxes apply to those.</summary>
    public bool HasOwn
    {
        get => _jumps.HasOwn;
        set => _jumps.HasOwn = value;
    }

    /// <summary>With only one character it makes no difference, unless they already had their own.</summary>
    public bool CanHaveOwn => _jumps.Pilot is not null && (_jumps.HasSeveral || _jumps.HasOwn);

    public string OwnText => Strings.Format(Strings.OwnShipFor, _jumps.Pilot);

    public string FollowText => _jumps is { HasSeveral: true, Pilot: { } pilot } ? Strings.Format(Strings.JumpRangeFollowsNamed, pilot) : Strings.JumpRangeFollows;

    public string RangeText => Strings.Format(Strings.JumpRangeIs, TravelText.LightYears(_jumps.Drive.Range));

    public bool ShowRange
    {
        get => _jumps.ShowsRange;
        set => _travel.Routes.ChangeLayers(layers => layers with { Range = value });
    }

    public bool ShowBeacons
    {
        get => _travel.Routes.Layers.Beacons;
        set => _travel.Routes.ChangeLayers(layers => layers with { Beacons = value });
    }

    public bool HasOrigins => Origins.Count > 0;

    public IReadOnlyList<StopItem> Origins { get; private set; } = [];

    /// <summary>How many systems are in range. Null if there is no system to measure from.</summary>
    public string? ReachText => _jumps.AllOrigins.IsEmpty ? null : Strings.Format(Strings.JumpReach, _jumps.Reach.Length);

    public string ShowFromText => Selected is { } system ? Strings.Format(Strings.JumpShowFromNamed, _maps.Name(system.Id)) : Strings.JumpShowFromNothing;

    /// <summary>The starting system.</summary>
    public SystemEntry From { get; }

    /// <summary>The destination.</summary>
    public SystemEntry To { get; }

    /// <summary>Adds a waypoint, then clears itself for the next one.</summary>
    public SystemEntry Next { get; }

    public IReadOnlyList<StopItem> Waypoints { get; private set; } = [];

    public bool HasWaypoints => Waypoints.Count > 0;

    /// <summary>Describes what <see cref="FromPlaceCommand"/> would do. Null if the active character's location is unknown, or if the ship already starts there.</summary>
    public string? FromPlaceText => _jumps.Place is { } place && place != _jumps.Start && _maps.Data.Find(place) is not null ? Strings.Format(Strings.JumpUsePlace, _maps.Name(place), _jumps.Pilot) : null;

    public bool HasPlan => _jumps.Plan is not null;

    /// <summary>There is something to clear or swap.</summary>
    public bool HasEnds => _jumps.Start is not null || _jumps.End is not null || HasWaypoints;

    /// <summary>The player has chosen midpoints, not just waypoints.</summary>
    public bool HasPicks => _jumps.Plan?.Picks.Any(pick => !pick.IsWaypoint) == true;

    public IReadOnlyList<JumpItem> Steps { get; private set; } = [];

    /// <summary>The boxes for the start, the destination and the ship are open. Closing them leaves more room for the timeline.</summary>
    [ObservableProperty]
    public partial bool ShowsSetup { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsOptions { get; set; }

    /// <summary>The start, waypoints and destination in one line, or what the panel is for.</summary>
    public string StopsText => _jumps is { Start: { } start, End: { } end } ? string.Join(" → ", _jumps.Waypoints.Prepend(start).Append(end).Select(system => _maps.Name(system))) : Strings.JumpPlanTitle;

    /// <summary>This route has been copied. Reset when the route changes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial bool IsCopied { get; private set; }

    public string CopyText => IsCopied ? Strings.Copied : Strings.RouteCopy;

    /// <summary>There is a route, and it reaches the destination.</summary>
    public bool HasRoute => _jumps.Route is { Unreachable: null, Jumps: > 0 };

    /// <summary>The key figures of the route.</summary>
    public IReadOnlyList<Metric> Metrics { get; private set; } = [];

    /// <summary>Why there is no route. Null if there is one, or nothing to plan.</summary>
    public string? Problem => _jumps.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop)) : null;

    public IReadOnlyList<StopItem> Avoided { get; private set; } = [];

    public bool HasAvoided => Avoided.Count > 0;

    /// <summary>The same in one sentence, for places with less room. Null without a route.</summary>
    public string? Summary => !HasRoute ? null
        : _jumps.Isotopes is { } isotopes ? Strings.Format(Strings.JumpSummaryFuel, _jumps.Route.Jumps, _jumps.Route.Jumps - 1, TravelText.LightYears(_jumps.Route.LightYears), TravelText.Time(_jumps.Route.Waits), TravelText.Amount(isotopes))
        : Strings.Format(Strings.JumpSummary, _jumps.Route.Jumps, _jumps.Route.Jumps - 1, TravelText.LightYears(_jumps.Route.LightYears), TravelText.Time(_jumps.Route.Waits));

    /// <summary>One name per line.</summary>
    [ObservableProperty]
    public partial string BeaconText { get; set; }

    /// <summary>Lines that are not a system. Null if all are.</summary>
    public string? BeaconProblem { get; private set; }

    private JumpSettings Settings => _jumps.Settings;

    private JumpFuel Fuel => _jumps.Fuel;

    private SolarSystem? Selected => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    // An incomplete route is no use to anybody who does not know that it is incomplete.
    private bool CanShare => HasRoute;

    private bool HasSelected => Selected is not null;

    partial void OnBeaconTextChanged(string value)
    {
        var lines = value.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).Select(line => (Line: line, System: _names.Find(line))).ToList();
        _travel.SetBeacons(lines.Select(line => line.System).OfType<SystemId>());
        string[] unknown = [.. lines.Where(line => line.System is null).Select(line => line.Line)];
        BeaconProblem = unknown.Length > 0 ? Strings.Format(Strings.BeaconsUnknown, string.Join(", ", unknown)) : null;
        OnPropertyChanged(nameof(BeaconProblem));
    }

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void ShowFrom() => _jumps.ShowFrom(Selected!.Id, true);

    [RelayCommand]
    private void HideRanges() => _jumps.ClearOrigins();

    [RelayCommand]
    private void FromPlace() => _jumps.SetStart(_jumps.Place);

    [RelayCommand]
    private void Swap() => _jumps.Swap();

    [RelayCommand]
    private void Again() => _jumps.Again();

    [RelayCommand]
    private void ReleaseAll() => _jumps.ReleaseAll();

    [RelayCommand]
    private void Clear() => _jumps.Clear();

    [RelayCommand(CanExecute = nameof(CanShare))]
    private Task OpenDotlan() => _actions.OpenAsync(SystemLinks.Dotlan(_jumps.Route, _maps.Data, Settings.Ship, Settings.Skill, Fuel));

    [RelayCommand(CanExecute = nameof(CanShare))]
    private async Task Copy()
    {
        var (route, fuel) = (_jumps.Route, Fuel);
        bool copied = await _actions.CopyAsync(RouteText.Capital(route, _jumps.Plan!, _maps.Data, Settings.Ship, Settings.Skill, fuel), Strings.JumpPlanTitle);
        IsCopied = copied && route == _jumps.Route && fuel == Fuel;
    }

    private void Change(JumpSettings changed)
    {
        if (changed != Settings)
        {
            _jumps.Change(changed);
            OnPropertyChanged(string.Empty);
        }
    }

    private void OnRoutesChanged()
    {
        // The beacons are saved there. While the player is typing here, their text is left as it is.
        OnPropertyChanged(nameof(ShowRange));
        OnPropertyChanged(nameof(ShowBeacons));
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(ShowFromText));
        From.NotifySelectedChanged();
        To.NotifySelectedChanged();
        Next.NotifySelectedChanged();
        ShowFromCommand.NotifyCanExecuteChanged();
        foreach (var step in Steps)
        {
            step.NotifySelectedChanged();
        }
    }

    // The names or the security colours have changed.
    private void OnReplaced()
    {
        _shown = null;
        Refresh();
    }

    private void Refresh()
    {
        Origins = StopList.Make(_jumps.Origins, system => _maps.Name(system), system => _maps.Place(system), _navigation.ShowSystem, null, i => _jumps.ShowFrom(_jumps.Origins[i], false));
        Avoided = AvoidList.Make(_travel.Routes, _maps, _navigation);
        Waypoints = StopList.Make(_jumps.Waypoints, system => _maps.Name(system), system => _maps.Place(system), _navigation.ShowSystem, _jumps.MoveWaypoint, i => _jumps.RemoveWaypoint(_jumps.Waypoints[i]));
        From.Refresh();
        To.Refresh();
        if (_shown != (_jumps.Route, Fuel))
        {
            _shown = (_jumps.Route, Fuel);
            IsCopied = false;
            Steps = [.. _jumps.Route.Steps.Select(Make)];
            Metrics = !HasRoute ? [] :
            [
                new(Strings.JumpTileJumps, _jumps.Route.Jumps.ToString(Strings.Culture)),
                new(Strings.JumpTileStops, (_jumps.Route.Jumps - 1).ToString(Strings.Culture)),
                new(Strings.JumpTileDistance, TravelText.LightYears(_jumps.Route.LightYears)),
                new(Strings.JumpTileWaiting, TravelText.Time(_jumps.Route.Waits)),
                .. _jumps.Isotopes is { } isotopes ? new[] { new Metric(Strings.JumpTileIsotopes, TravelText.Amount(isotopes)) } : [],
            ];
        }
        else
        {
            // The list is kept while the player only opens part of it, so that it does not lose its place.
            foreach (var step in Steps)
            {
                step.NotifyAllChanged();
            }
        }

        CopyCommand.NotifyCanExecuteChanged();
        OpenDotlanCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(string.Empty);
    }

    private JumpItem Make(JumpStep step, int number)
    {
        var others = _jumps.Instead(number);
        bool isEnd = _jumps.Route.Unreachable is null && number == _jumps.Route.Steps.Length - 1;
        var copy = new AsyncRelayCommand(() => _actions.CopyAsync(_maps.Data[step.System].Name.English));
        return new JumpItem(_jumps, _navigation, number, isEnd, step, _maps.LookOf(step.System), new RelayCommand(Show), copy, others, MakeOther);

        // As in SMT, looking at a midpoint also shows its alternatives.
        void Show()
        {
            _navigation.ShowSystem(step.System);
            if (!others.IsEmpty)
            {
                _jumps.Look(number);
            }
        }

        AlternativeMidpoint MakeOther(SystemId system)
        {
            var steps = _jumps.Route.Steps;
            string distance = $"{TravelText.LightYears(_jumps.Distance(steps[number - 1].System, system))} + {TravelText.LightYears(_jumps.Distance(system, steps[number + 1].System))}";
            return new AlternativeMidpoint(_maps.LookOf(system), distance, new RelayCommand(() => _jumps.Use(system, number)));
        }
    }
}
