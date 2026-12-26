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
/// <param name="Others">Systems to stop in instead.</param>
public sealed record JumpItem(string Name, string Place, string Text, IRelayCommand Show, IReadOnlyList<OtherMid> Others, string OthersText)
{
    public bool HasOthers => Others.Count > 0;
}

public sealed record OtherMid(string Name, IRelayCommand Use);

/// <summary>What a ship with a jump drive reaches, the way it takes to somewhere further away, and the beacons it can jump to.</summary>
public sealed partial class JumpsViewModel : PanelViewModel
{
    public const string PanelId = "jumps";

    private const int MostOthers = 24;

    private readonly TravelService _travel;
    private readonly JumpService _jumps;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SystemActions _actions;
    private readonly SystemNames _names;

    public JumpsViewModel(string id, TravelService travel, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_travel, _jumps, _maps, _navigation, _actions, _names) = (travel, travel.Jumps, maps, navigation, actions, new SystemNames(maps.Data));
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

    public string AddText => Selected is { } system ? Strings.Format(Strings.AddStopNamed, _maps.Name(system.Id)) : Strings.AddStopNothing;

    public IReadOnlyList<StopItem> Stops { get; private set; } = [];

    public bool HasStops => Stops.Count > 0;

    public IReadOnlyList<JumpItem> Steps { get; private set; } = [];

    /// <summary>Null until there is a start and a destination.</summary>
    public string? Summary => _jumps.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop))
        : _jumps.Route.Jumps == 0 ? null
        : Strings.Format(Strings.JumpSummary, _jumps.Route.Jumps, _jumps.Route.Steps.Skip(1).Count(step => !step.IsStop), TravelText.LightYears(_jumps.Route.LightYears), WorldText.Length(_jumps.Route.Waits));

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

    // The ship can start anywhere, but it can only jump into systems without the protection of high security.
    private bool CanAdd => Selected is { } system && (!HasStops || _jumps.CanJumpInto(system.Id));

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

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void AddSelected() => _jumps.AddStop(Selected!.Id);

    [RelayCommand]
    private void Clear() => _jumps.ClearStops();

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
        OnPropertyChanged(nameof(AddText));
        ShowFromCommand.NotifyCanExecuteChanged();
        AddSelectedCommand.NotifyCanExecuteChanged();
    }

    private void Refresh()
    {
        Origins = StopList.Make(_jumps.Origins, system => _maps.Name(system), system => _maps.Place(system), _navigation.ShowSystem, null, i => _jumps.ShowFrom(_jumps.Origins[i], false));
        Stops = StopList.Make(_jumps.Stops, system => _maps.Name(system), system => _maps.Place(system), _navigation.ShowSystem, _jumps.MoveStop, _jumps.RemoveStop);
        Steps = [.. _jumps.Route.Steps.Select(Make)];
        AddSelectedCommand.NotifyCanExecuteChanged();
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
            string.Create(CultureInfo.InvariantCulture, $"{(number > 0 ? $"{number}  " : "")}{_maps.Name(step.System)}"), _maps.Place(step.System), text, new RelayCommand(() => _navigation.ShowSystem(step.System)),
            [.. others.Take(MostOthers).Select(other => new OtherMid($"{_maps.Name(other.System)} ({_maps.Data[other.System].Security.ToShortText()})", new RelayCommand(() => _jumps.Use(other.System, number))))],
            others.Length > MostOthers ? Strings.Format(Strings.JumpInsteadSome, MostOthers, others.Length) : Strings.JumpInstead);
    }
}
