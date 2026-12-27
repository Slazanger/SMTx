using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>One jump of the way.</summary>
/// <param name="others">Systems to stop in instead.</param>
public sealed class JumpItem(JumpService jumps, int number, string name, string place, string text, IRelayCommand show, IReadOnlyList<SystemId> others, Func<SystemId, OtherMid> make) : ObservableObject
{
    public string Name => name;

    public string Place => place;

    public string Text => text;

    public IRelayCommand Show => show;

    public bool HasOthers => others.Count > 0;

    public string OthersText => Strings.Format(Strings.JumpInstead, others.Count);

    /// <summary>The player chose this system.</summary>
    public bool IsPicked { get; } = jumps.IsPicked(number);

    public IRelayCommand Release { get; } = new RelayCommand(() => jumps.Release(number));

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

    internal void Tell() => OnPropertyChanged(string.Empty);
}

/// <param name="Place">Its security and region.</param>
/// <param name="Distance">Of the jump to it and the one after it.</param>
public sealed record OtherMid(string Name, string Place, string Distance, IRelayCommand Use);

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
    private JumpRoute? _shown;

    public JumpsViewModel(string id, TravelService travel, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_travel, _jumps, _maps, _navigation, _actions, _names) = (travel, travel.Jumps, maps, navigation, actions, new SystemNames(maps.Data));
        From = new SystemEntry(maps, navigation, Strings.JumpFrom, () => _jumps.Start, _jumps.SetStart);
        To = new SystemEntry(maps, navigation, Strings.JumpTo, () => _jumps.End, _jumps.SetEnd);
        _jumps.Changed += Refresh;
        travel.Routes.Changed += OnRoutesChanged;
        navigation.SelectionChanged += OnSelectionChanged;
        OnDispose(() =>
        {
            _jumps.Changed -= Refresh;
            travel.Routes.Changed -= OnRoutesChanged;
            navigation.SelectionChanged -= OnSelectionChanged;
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

    // A number box gives null while it is empty.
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

    public static decimal BestSkill => JumpDrive.BestSkill;

    public static decimal MostTired => 300;

    /// <summary>The fatigue of the pilot before the first jump, in minutes.</summary>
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
        get => Settings.ShowRange;
        set => Change(Settings with { ShowRange = value });
    }

    public bool ShowBeacons
    {
        get => _travel.Routes.Settings.ShowBeacons;
        set => _travel.Routes.ChangeSettings(s => s with { ShowBeacons = value });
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

    /// <summary>What <see cref="FromPlaceCommand"/> would do. Null if nobody knows where the active character is, or if the ship starts there already.</summary>
    public string? FromPlaceText => _jumps.Place is { } place && place != _jumps.Start && _maps.Data.Find(place) is not null ? Strings.Format(Strings.JumpUsePlace, _maps.Name(place), _jumps.Pilot) : null;

    public bool HasPlan => _jumps.Plan is not null;

    public bool HasEnds => _jumps.Start is not null || _jumps.End is not null;

    /// <summary>The player chose where to stop.</summary>
    public bool HasPicks => _jumps.Plan is { Picks.IsEmpty: false };

    /// <summary>There is a stop that can be another one.</summary>
    public bool HasOthers => Steps.Any(step => step.HasOthers);

    public IReadOnlyList<JumpItem> Steps { get; private set; } = [];

    /// <summary>Null until there is a start and a destination.</summary>
    public string? Summary => _jumps.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop))
        : _jumps.Route.Jumps == 0 ? null
        : Strings.Format(Strings.JumpSummary, _jumps.Route.Jumps, _jumps.Route.Jumps - 1, TravelText.LightYears(_jumps.Route.LightYears), WorldText.Length(_jumps.Route.Waits));

    /// <summary>One name on each line.</summary>
    [ObservableProperty]
    public partial string BeaconText { get; set; }

    /// <summary>Lines that are no system. Null if all are.</summary>
    public string? BeaconProblem { get; private set; }

    private JumpSettings Settings => _jumps.Settings;

    private SolarSystem? Selected => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    // Half a way is no use to anybody who is not told so.
    private bool CanCopy => _jumps.Route is { Unreachable: null, Jumps: > 0 };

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
    private void ReleaseAll() => _jumps.ReleaseAll();

    [RelayCommand]
    private void Clear() => _jumps.Clear();

    [RelayCommand(CanExecute = nameof(CanCopy))]
    private Task Copy()
    {
        // English, like a route by gate, because pilots of every language read it.
        var text = new StringBuilder("Capital Route\n=============\n");
        foreach (var step in _jumps.Route.Steps)
        {
            text.Append(_maps.Data[step.System].Name.English);
            text.Append(step.LightYears > 0 ? string.Create(CultureInfo.InvariantCulture, $"  ({step.LightYears:0.00} LY)\n") : "\n");
        }

        return _actions.CopyAsync(text.ToString(), Strings.JumpPlanTitle);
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
        ShowFromCommand.NotifyCanExecuteChanged();
    }

    private void Refresh()
    {
        Origins = StopList.Make(_jumps.Origins, system => _maps.Name(system), system => _maps.Place(system), _navigation.ShowSystem, null, i => _jumps.ShowFrom(_jumps.Origins[i], false));
        From.Refresh();
        To.Refresh();
        if (_shown != _jumps.Route)
        {
            _shown = _jumps.Route;
            Steps = [.. _jumps.Route.Steps.Select(Make)];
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
        OnPropertyChanged(string.Empty);
    }

    private JumpItem Make(JumpStep step, int number)
    {
        string text = number == 0 ? Strings.JumpStart : string.Join(" · ", new[]
        {
            TravelText.LightYears(step.LightYears),
            step.Wait > TimeSpan.Zero ? Strings.Format(Strings.JumpWait, WorldText.Length(step.Wait)) : null,
            Strings.Format(Strings.JumpTired, WorldText.Length(step.Tired.Fatigue)),
        }.OfType<string>());
        var others = _jumps.Instead(number);
        return new JumpItem(
            _jumps, number, string.Create(CultureInfo.InvariantCulture, $"{(number > 0 ? $"{number}  " : "")}{_maps.Name(step.System)}"), _maps.Place(step.System), text, new RelayCommand(Show), others, MakeOther);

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
            return new OtherMid(_maps.Name(system), _maps.Place(system), distance, new RelayCommand(() => _jumps.Use(system, number)));
        }
    }
}
