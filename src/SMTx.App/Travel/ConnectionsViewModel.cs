using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Core.Sources;

namespace SMTx.App.Travel;

/// <summary>One jump bridge, both ends together.</summary>
public sealed partial class BridgeItem(JumpBridge bridge, string name, string note, RouteService routes, Action show)
{
    public string Name => name;

    public string Note => note;

    public bool IsOn
    {
        get => !bridge.IsOff;
        set
        {
            if (value == bridge.IsOff)
            {
                routes.Switch(bridge, !value);
            }
        }
    }

    [RelayCommand]
    private void Show() => show();

    [RelayCommand]
    private void Remove() => routes.Forget(bridge);
}

/// <summary>Everything between systems that is not a stargate: the jump bridges of the player's alliance, and the wormholes of Thera and Turnur.</summary>
public sealed partial class ConnectionsViewModel : PanelViewModel
{
    private readonly TravelService _travel;
    private readonly RouteService _routes;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SystemActions _actions;
    private readonly SystemNames _names;
    private int _minute;

    public ConnectionsViewModel(string id, TravelService travel, LiveData live, WorldData world, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_travel, _routes, _live, _world, _maps, _navigation, _actions, _names) = (travel, travel.Routes, live, world, maps, navigation, actions, new SystemNames(maps.Data));
        _routes.Changed += Refresh;
        travel.Game.Changed += Refresh;
        live.Ticked += OnTicked;
        world.StatusChanged += Refresh;
        OnDispose(() =>
        {
            _routes.Changed -= Refresh;
            travel.Game.Changed -= Refresh;
            live.Ticked -= OnTicked;
            world.StatusChanged -= Refresh;
        });
        Refresh();
    }

    public static PanelInfo Info(TravelService travel, LiveData live, WorldData world, MapWorkspace maps, Navigation navigation, SystemActions actions) => new(
        "connections", () => Strings.PanelConnections, Icons.Connections, id => new ConnectionsViewModel(id, travel, live, world, maps, navigation, actions));

    public IReadOnlyList<BridgeItem> Bridges { get; private set; } = [];

    public bool HasBridges => Bridges.Count > 0;

    /// <summary>How many there are, how many lack an ID, and how many are not to be used.</summary>
    public string BridgeSummary => Strings.Format(Strings.BridgeSummary, _routes.Bridges.Length, _routes.Bridges.Count(bridge => !bridge.IsComplete), _routes.Bridges.Count(bridge => bridge.IsOff));

    /// <summary>What the player pasted.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    public partial string Pasted { get; set; } = "";

    /// <summary>What came of the last list that was read.</summary>
    [ObservableProperty]
    public partial string? ImportNews { get; private set; }

    public bool CanSearch => _travel.Game.CanSearch;

    public bool CannotSearch => !CanSearch && !_travel.Game.IsSearching;

    public string? SearchNews => _travel.Game.SearchNews;

    public bool ShowBridges
    {
        get => _routes.Settings.ShowBridges;
        set => _routes.ChangeSettings(s => s with { ShowBridges = value });
    }

    public bool AnimateBridges
    {
        get => _routes.Settings.AnimateBridges;
        set => _routes.ChangeSettings(s => s with { AnimateBridges = value });
    }

    public bool ShowHoles
    {
        get => _routes.Settings.ShowHoles;
        set => _routes.ChangeSettings(s => s with { ShowHoles = value });
    }

    public IReadOnlyList<Choice<HoleSize>> Sizes { get; } = TravelText.Sizes;

    public Choice<HoleSize>? Size
    {
        get => Sizes.First(choice => choice.Value == _routes.Settings.Ship);
        set
        {
            if (value is not null)
            {
                _routes.ChangeWay(s => s with { Ship = value.Value });
            }
        }
    }

    /// <summary>Whose ship this is. Null while it is everybody's.</summary>
    public string? SizeNote => _routes.HasOwnWay ? Strings.Format(Strings.OwnWayOnly, _routes.Traveller) : null;

    public IReadOnlyList<Row> Holes { get; private set; } = [];

    /// <summary>Why the list of wormholes is empty. Null if it is not.</summary>
    public string? NoHoles => Holes.Count > 0 ? null
        : _world.WormholeStatus is { State: SourceState.Unavailable } status ? Strings.Format(Strings.HolesFailed, status.Problem)
        : _world.Wormholes is null ? Strings.HolesNotYet : Strings.HolesNone;

    private bool HasPasted => !string.IsNullOrWhiteSpace(Pasted);

    protected override IDisposable? Lease() => _world.Use(WorldParts.Wormholes);

    [RelayCommand(CanExecute = nameof(HasPasted))]
    private void Import()
    {
        var ends = JumpBridges.Read(Pasted, _names, out int unread);
        int changes = _routes.Learn(ends);
        ImportNews = Strings.Format(Strings.BridgesFound, ends.Length, changes) + (unread > 0 ? " " + Strings.Format(Strings.BridgesUnread, unread) : "");
        if (ends.Length > 0 && unread == 0)
        {
            Pasted = "";
        }
    }

    [RelayCommand]
    private Task Export() => _actions.CopyAsync(JumpBridges.Write(_routes.Bridges, _maps.Data), Strings.BridgesTitle);

    [RelayCommand]
    private void Clear() => _routes.ForgetBridges();

    [RelayCommand]
    private Task Search() => _travel.Game.SearchAsync();

    private void OnTicked()
    {
        // The time that is left of a wormhole is shown in minutes.
        if (IsShown && _live.Now.Minute != _minute)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        _minute = _live.Now.Minute;
        Bridges =
        [
            .. _routes.Bridges.Select(bridge => (Bridge: bridge, Name: $"{_maps.Name(bridge.A)} » {_maps.Name(bridge.B)}")).OrderBy(item => item.Name, StringComparer.CurrentCulture)
                .Select(item => new BridgeItem(item.Bridge, item.Name, NoteOf(item.Bridge), _routes, () => _navigation.ShowSystem(item.Bridge.A))),
        ];
        Holes = [.. _routes.Holes.OrderByDescending(hole => hole.Hub.Value).ThenBy(hole => hole.Region, StringComparer.Ordinal).ThenBy(hole => hole.SystemName, StringComparer.Ordinal).Select(Make)];
        OnPropertyChanged(string.Empty);
    }

    private string NoteOf(JumpBridge bridge)
    {
        var notes = new List<string> { TravelText.LightYears(_travel.Jumps.Distance(bridge.A, bridge.B)) };
        if (!bridge.IsComplete)
        {
            notes.Add(Strings.BridgeIncomplete);
        }

        if (!bridge.IsOff && TravelText.Of(bridge, _routes.RightsOf(_routes.Traveller), _routes.Traveller, _maps) is { } access)
        {
            notes.Add(access);
        }

        return string.Join(" · ", notes);
    }

    private Row Make(WormholeLink hole)
    {
        string hub = _maps.Name(hole.Hub);
        bool isOnMap = _maps.Data.Find(hole.System) is not null;
        string size = hole.Size is { } known ? TravelText.Of(known) : Strings.HoleUnknown;
        return new Row(
            $"{hub} » {(isOnMap ? _maps.Name(hole.System) : hole.SystemName)}",
            $"{Strings.Format(Strings.HoleSignatures, hub, hole.HubSignature, hole.Signature)}\n{size} · {Strings.Format(Strings.HoleLeft, WorldText.Length(hole.Expires - _live.Now))}",
            _maps.Theme.Wormhole, new RelayCommand(() =>
            {
                if (isOnMap)
                {
                    _navigation.ShowSystem(hole.System);
                }
            }),
            isOnMap ? _maps.Place(hole.System) : hole.Region);
    }
}
