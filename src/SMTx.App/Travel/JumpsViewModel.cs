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

/// <summary>A stop on the way: where it starts, a system in between, or where it goes.</summary>
/// <param name="end">Whether the way ends there. The last step of a way that leads nowhere is no end.</param>
/// <param name="others">Systems to stop in instead.</param>
public sealed class JumpItem(JumpService jumps, Navigation navigation, int number, bool end, JumpStep step, SystemLook look, IRelayCommand show, IRelayCommand copy, IReadOnlyList<SystemId> others, Func<SystemId, OtherMid> make)
    : ObservableObject
{
    public SystemLook Look => look;

    /// <summary>How many jumps lead there.</summary>
    public string Number { get; } = number.ToString(Strings.Culture);

    public bool IsStart => number == 0;

    public bool IsEnd => end;

    /// <summary>Neither end, so it has a number.</summary>
    public bool IsMid => !IsStart && !end;

    public bool IsLast { get; } = number == jumps.Route.Steps.Length - 1;

    /// <summary>The player chose this system instead of another.</summary>
    public bool IsPicked { get; } = jumps.IsPicked(number);

    /// <summary>The player wants to go here.</summary>
    public bool IsWaypoint { get; } = jumps.IsWaypoint(number);

    /// <summary>It is there because of the player.</summary>
    public bool IsChosen => IsPicked || IsWaypoint;

    /// <summary>What is special about it. Null for a stop that the planner chose.</summary>
    public string? Badge => Kind?.ToUpper(Strings.Culture);

    /// <summary>Of the jump that leads there.</summary>
    public string? Distance { get; } = number == 0 ? null : TravelText.LightYears(step.LightYears);

    /// <summary>How long the drive needs before that jump. Null for the start.</summary>
    public string? Wait { get; } = number == 0 ? null : TravelText.Time(step.Wait);

    /// <summary>How tired the pilot is right after it. Null for the start.</summary>
    public string? Fatigue { get; } = number == 0 ? null : TravelText.Time(step.Tired.Fatigue);

    /// <summary>What a screen reader says.</summary>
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

    /// <summary>The player looks at the other systems. Only one step at a time, because a map shows them too.</summary>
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

    /// <summary>Made only once somebody looks: there can be hundreds for every step.</summary>
    public IReadOnlyList<OtherMid> Others => IsOpen ? field ??= [.. others.Select(make)] : [];

    private string? Kind => IsStart ? Strings.JumpStart : end ? Strings.JumpDestination : IsWaypoint ? Strings.Waypoint : IsPicked ? Strings.JumpManual : null;

    internal void Tell() => OnPropertyChanged(string.Empty);

    internal void TellSelected() => OnPropertyChanged(nameof(IsSelected));
}

/// <param name="Distance">Of the jump to it and the one after it.</param>
public sealed record OtherMid(SystemLook Look, string Distance, IRelayCommand Use)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => $"{Look}, {Distance}";
}

/// <summary>What a ship with a jump drive reaches, the way it takes to somewhere further away, and the beacons it can jump to.</summary>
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

    public static PanelInfo Info(TravelService travel, MapWorkspace maps, Navigation navigation, SystemActions actions) => new(
        PanelId, () => Strings.PanelJumps, Icons.Jumps, id => new JumpsViewModel(id, travel, maps, navigation, actions));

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

    /// <summary>The ship burns isotopes. Jump bridges do not.</summary>
    public bool HasFuel => Settings.Ship != JumpClass.Ansiblex;

    public bool IsIndustrial => Settings.Ship == JumpClass.Industrial;

    public bool IsFreighter => IsIndustrial && Fuel.Industrial != IndustrialShip.Rorqual;

    public IReadOnlyList<Choice<IndustrialShip>> Industrials { get; } = TravelText.Industrials;

    /// <summary>Which jump freighter it is, or the Rorqual. They burn different amounts.</summary>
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

    /// <summary>Nobody can fly a jump freighter without the first level.</summary>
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

    public static decimal MostTired => 300;

    /// <summary>The fatigue of the pilot before the first jump, in minutes. A number box gives null while it is empty.</summary>
    public decimal? Tired
    {
        get => (decimal)_jumps.Tired.TotalMinutes;
        set
        {
            if (value is { } minutes)
            {
                _jumps.Tired = TimeSpan.FromMinutes((double)Math.Clamp(minutes, 0, MostTired));
            }
        }
    }

    /// <summary>Whether the active character has a ship and a skill of their own. Then the boxes are about those.</summary>
    public bool HasOwn
    {
        get => _jumps.HasOwn;
        set => _jumps.HasOwn = value;
    }

    /// <summary>With one character there is no difference, unless they had their own before.</summary>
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

    /// <summary>How many systems are in reach. Null without a place to count from.</summary>
    public string? ReachText => _jumps.AllOrigins.IsEmpty ? null : Strings.Format(Strings.JumpReach, _jumps.Reach.Length);

    public string ShowFromText => Selected is { } system ? Strings.Format(Strings.JumpShowFromNamed, _maps.Name(system.Id)) : Strings.JumpShowFromNothing;

    /// <summary>Where the ship is.</summary>
    public SystemEntry From { get; }

    /// <summary>Where it goes.</summary>
    public SystemEntry To { get; }

    /// <summary>Adds a waypoint and is empty again, for the next one.</summary>
    public SystemEntry Next { get; }

    public IReadOnlyList<StopItem> Waypoints { get; private set; } = [];

    public bool HasWaypoints => Waypoints.Count > 0;

    /// <summary>What <see cref="FromPlaceCommand"/> would do. Null if nobody knows where the active character is, or if the ship starts there already.</summary>
    public string? FromPlaceText => _jumps.Place is { } place && place != _jumps.Start && _maps.Data.Find(place) is not null ? Strings.Format(Strings.JumpUsePlace, _maps.Name(place), _jumps.Pilot) : null;

    public bool HasPlan => _jumps.Plan is not null;

    /// <summary>There is something to clear or to swap.</summary>
    public bool HasEnds => _jumps.Start is not null || _jumps.End is not null || HasWaypoints;

    /// <summary>The player chose where to stop, other than with waypoints.</summary>
    public bool HasPicks => _jumps.Plan?.Picks.Any(pick => !pick.IsWaypoint) == true;

    public IReadOnlyList<JumpItem> Steps { get; private set; } = [];

    /// <summary>The boxes for the ends and the ship are open. Without them the timeline has more room.</summary>
    [ObservableProperty]
    public partial bool ShowsSetup { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsOptions { get; set; }

    /// <summary>The ends and the waypoints in one line, or what the panel is for.</summary>
    public string WayText => _jumps is { Start: { } start, End: { } end } ? string.Join(" → ", _jumps.Waypoints.Prepend(start).Append(end).Select(system => _maps.Name(system))) : Strings.JumpPlanTitle;

    /// <summary>This way was copied. Another one was not yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial bool IsCopied { get; private set; }

    public string CopyText => IsCopied ? Strings.Copied : Strings.RouteCopy;

    /// <summary>There is a way, and it leads to the destination.</summary>
    public bool HasWay => _jumps.Route is { Unreachable: null, Jumps: > 0 };

    /// <summary>The way in a few numbers.</summary>
    public IReadOnlyList<Metric> Metrics { get; private set; } = [];

    /// <summary>Why there is no way. Null if there is one, or nothing to plan.</summary>
    public string? Problem => _jumps.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop)) : null;

    public IReadOnlyList<StopItem> Avoided { get; private set; } = [];

    public bool HasAvoided => Avoided.Count > 0;

    /// <summary>The same in one sentence, for where there is less room. Null without a way.</summary>
    public string? Summary => !HasWay ? null
        : _jumps.Isotopes is { } isotopes ? Strings.Format(Strings.JumpSummaryFuel, _jumps.Route.Jumps, _jumps.Route.Jumps - 1, TravelText.LightYears(_jumps.Route.LightYears), TravelText.Time(_jumps.Route.Waits), TravelText.Amount(isotopes))
        : Strings.Format(Strings.JumpSummary, _jumps.Route.Jumps, _jumps.Route.Jumps - 1, TravelText.LightYears(_jumps.Route.LightYears), TravelText.Time(_jumps.Route.Waits));

    /// <summary>One name on each line.</summary>
    [ObservableProperty]
    public partial string BeaconText { get; set; }

    /// <summary>Lines that are no system. Null if all are.</summary>
    public string? BeaconProblem { get; private set; }

    private JumpSettings Settings => _jumps.Settings;

    private JumpFuel Fuel => _jumps.Fuel;

    private SolarSystem? Selected => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    // Half a way is no use to anybody who is not told so.
    private bool CanShare => HasWay;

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
        // The beacons are saved there. While the player types here, their text stays as it is.
        OnPropertyChanged(nameof(ShowRange));
        OnPropertyChanged(nameof(ShowBeacons));
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(ShowFromText));
        From.TellSelected();
        To.TellSelected();
        Next.TellSelected();
        ShowFromCommand.NotifyCanExecuteChanged();
        foreach (var step in Steps)
        {
            step.TellSelected();
        }
    }

    // Names or the colours of security are other ones now.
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
            Metrics = !HasWay ? [] :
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
            // The list stays while the player only opens a part of it, so that it does not lose its place.
            foreach (var step in Steps)
            {
                step.Tell();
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

        // As in SMT, a look at a stop also shows what there is instead.
        void Show()
        {
            _navigation.ShowSystem(step.System);
            if (!others.IsEmpty)
            {
                _jumps.Look(number);
            }
        }

        OtherMid MakeOther(SystemId system)
        {
            var steps = _jumps.Route.Steps;
            string distance = $"{TravelText.LightYears(_jumps.Distance(steps[number - 1].System, system))} + {TravelText.LightYears(_jumps.Distance(system, steps[number + 1].System))}";
            return new OtherMid(_maps.LookOf(system), distance, new RelayCommand(() => _jumps.Use(system, number)));
        }
    }
}
