using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Travel;

/// <summary>The active character's route: its waypoints, every system along the way, the dangers there, and the options for finding it.</summary>
public sealed partial class RouteViewModel : PanelViewModel
{
    public const string PanelId = "route";

    private readonly TravelService _travel;
    private readonly RouteService _routes;
    private readonly LiveData _live;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SystemActions _actions;

    public RouteViewModel(string id, TravelService travel, LiveData live, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_travel, _routes, _live, _maps, _navigation, _actions) = (travel, travel.Routes, live, maps, navigation, actions);
        Recipients = new RecipientsViewModel(travel, live, maps, navigation);
        _routes.Changed += Refresh;
        travel.Game.Changed += Refresh;
        travel.Recipients.Changed += OnRecipientsChanged;
        navigation.SelectionChanged += OnSelectionChanged;
        OnDispose(() =>
        {
            _routes.Changed -= Refresh;
            travel.Game.Changed -= Refresh;
            travel.Recipients.Changed -= OnRecipientsChanged;
            navigation.SelectionChanged -= OnSelectionChanged;
            Recipients.Dispose();
        });
        Refresh();
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelRoute, Icons.Route, id => new RouteViewModel(id, app.Travel, app.Live, app.Maps, app.Navigation, actions));

    /// <summary>Sends a destination to some characters.</summary>
    public RecipientsViewModel Recipients { get; }

    /// <summary>Whether the active character has their own route options. If so, the boxes apply to those.</summary>
    public bool HasOwn
    {
        get => _routes.HasOwnRouteOptions;
        set => _routes.HasOwnRouteOptions = value;
    }

    /// <summary>With only one character it makes no difference, unless they already had their own.</summary>
    public bool CanHaveOwn => _routes.Traveller is not null && (_routes.HasSeveral || HasOwn);

    public string OwnText => Strings.Format(Strings.OwnWayFor, _routes.Traveller);

    /// <summary>Shows whose options these are, even while they are collapsed.</summary>
    public string OptionsText => HasOwn ? $"{Strings.RouteOptions} · {_routes.Traveller}" : Strings.RouteOptions;

    public IReadOnlyList<Choice<RouteMode>> Modes { get; } = TravelText.Modes;

    public Choice<RouteMode>? Mode
    {
        get => Modes.First(choice => choice.Value == Settings.Mode);
        set
        {
            // A box sets null while its list is changing. That is not a choice.
            if (value is not null)
            {
                _routes.ChangeRouteOptions(s => s with { Mode = value.Value });
            }
        }
    }

    public bool AroundDanger
    {
        get => Settings.AroundDanger;
        set => _routes.ChangeRouteOptions(s => s with { AroundDanger = value });
    }

    public bool Bridges
    {
        get => Settings.Bridges;
        set => _routes.ChangeRouteOptions(s => s with { Bridges = value });
    }

    public bool Thera
    {
        get => Settings.Thera;
        set => _routes.ChangeRouteOptions(s => s with { Thera = value });
    }

    public bool Turnur
    {
        get => Settings.Turnur;
        set => _routes.ChangeRouteOptions(s => s with { Turnur = value });
    }

    public bool Zarzakh
    {
        get => Settings.Zarzakh;
        set => _routes.ChangeRouteOptions(s => s with { Zarzakh = value });
    }

    public bool InGame
    {
        get => Settings.InGame;
        set => _routes.ChangeSettings(s => s with { InGame = value });
    }

    public bool EverySystem
    {
        get => Settings.EverySystem;
        set => _routes.ChangeSettings(s => s with { EverySystem = value });
    }

    public bool Animate
    {
        get => Settings.AnimateRoute;
        set => _routes.ChangeSettings(s => s with { AnimateRoute = value });
    }

    /// <summary>Where the route starts, and whose it is.</summary>
    public string StartText => _routes.Start is not { } start ? Strings.RouteNoStart
        : _routes.Traveller is { } traveller && !_routes.HasOwnStart ? Strings.Format(Strings.RouteFromCharacter, _maps.Name(start), traveller)
        : Strings.Format(Strings.RouteFrom, _maps.Name(start));

    public bool HasOwnStart => _routes.HasOwnStart;

    public bool HasStops => Stops.Count > 0;

    public IReadOnlyList<StopItem> Stops { get; private set; } = [];

    /// <summary>The length of the route, or why there is none. Null without a destination.</summary>
    public string? Summary => !HasStops || _routes.Start is null ? null
        : _routes.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop))
        : Strings.Format(Strings.JumpsCount, _routes.Route.Jumps);

    /// <summary>Why the route does not use some of the jump bridges. Null if the traveller may use all of them.</summary>
    public string? BridgeNote
    {
        get
        {
            if (!HasStops || !Settings.Bridges || _routes.Traveller is not { } traveller)
            {
                return null;
            }

            var (rights, wanted) = (_routes.RightsOf(traveller), _routes.Bridges.Where(bridge => !bridge.IsOff).ToList());
            int refused = wanted.Count(rights.Refuses);
            return refused == 0 ? null : Strings.Format(Strings.RouteBridgesRefused, traveller, refused, wanted.Count);
        }
    }

    /// <summary>An alternative route, and its advantage.</summary>
    public string? OtherText => _routes.Other is not { } other ? null
        : Strings.Format(Settings.AroundDanger ? Strings.RouteShorterWay : Strings.RouteSaferWay, other.Jumps, DangersOn(other), DangersOn(_routes.Route));

    public string OtherAction => Settings.AroundDanger ? Strings.RouteTakeShorter : Strings.RouteTakeSafer;

    public IReadOnlyList<Row> Steps { get; private set; } = [];

    public IReadOnlyList<StopItem> Avoided { get; private set; } = [];

    public bool HasAvoided => Avoided.Count > 0;

    public bool CanSetInGame => _travel.Game.CanSet && _routes.Route.Jumps > 0;

    public bool CannotSetInGame => !_travel.Game.CanSet;

    /// <summary>The result of the last change in the game. Null while the character list shows it.</summary>
    public string? News => Recipients is { IsOpen: true, HasSeveral: true } ? null : _travel.Game.RouteNews;

    /// <summary>Describes what <see cref="AddSelectedCommand"/> would do.</summary>
    public string AddText => Selected is { } system ? Strings.Format(Strings.AddStopNamed, _maps.Name(system.Id)) : Strings.AddStopNothing;

    private TravelSettings Settings => _routes.Settings;

    private SolarSystem? Selected => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    private bool HasSelected => Selected is not null;

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void AddSelected() => _routes.AddStop(Selected!.Id);

    [RelayCommand]
    private void ToggleAvoidDanger() => _routes.ChangeRouteOptions(s => s with { AroundDanger = !s.AroundDanger });

    [RelayCommand]
    private void StartHere() => _routes.StartAt(null);

    [RelayCommand]
    private void SetInGame() => _travel.Game.Set();

    [RelayCommand]
    private void Clear() => _routes.Clear();

    [RelayCommand]
    private Task Copy() => _actions.CopyAsync(RouteText.InGame(_routes.Route, _maps.Data), Strings.PanelRoute);

    private int DangersOn(Route route) => route.Steps.Count(step => step.By is { } link && _routes.Dangers.Of(link).Kinds != DangerKinds.None);

    private void OnRecipientsChanged() => OnPropertyChanged(nameof(News));

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(AddText));
        AddSelectedCommand.NotifyCanExecuteChanged();
    }

    private void Refresh()
    {
        Stops = StopList.Make(_routes.Stops, stop => _maps.Name(stop), stop => _maps.Place(stop), _navigation.ShowSystem, _routes.MoveStop, _routes.RemoveStop);
        Steps = [.. _routes.Route.Steps.Select((step, i) => Make(step, i))];
        Avoided = AvoidList.Make(_routes, _maps, _navigation);
        OnPropertyChanged(string.Empty);
    }

    private Row Make(RouteStep step, int number)
    {
        var danger = step.By is { } link ? _routes.Dangers.Of(link) : _routes.Dangers.Of(step.System);
        string? access = step.By is { Kind: LinkKind.Ansiblex } bridge ? TravelText.Of(_routes.RightsOf(_routes.Traveller).From(bridge.From), _routes.Traveller) : null;
        string text = string.Join('\n', new[] { TravelText.Of(step.By), access, TravelText.Of(danger) }.OfType<string>());
        string name = _maps.Name(step.System);
        return new Row(
            number == 0 ? name : string.Create(CultureInfo.InvariantCulture, $"{number}  {name}"), text, TravelText.ColourOf(danger, _maps.ColourOf(step.System, _maps.Options)),
            new RelayCommand(() => _navigation.ShowSystem(step.System)), step.IsStop && number > 0 ? $"{_maps.Place(step.System)} · {Strings.Waypoint}" : _maps.Place(step.System));
    }
}
