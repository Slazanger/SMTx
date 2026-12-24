using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Characters;

namespace SMTx.App.Characters;

/// <summary>Who is in the fleet, where and in what, and how they look on the map.</summary>
public sealed partial class FleetViewModel : PanelViewModel
{
    public const string PanelId = "fleet";

    private readonly FleetService _fleet;
    private readonly SignInService _signIn;
    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    public FleetViewModel(string id, FleetService fleet, SignInService signIn, WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings)
        : base(id)
    {
        (_fleet, _signIn, _world, _maps, _navigation, _settings) = (fleet, signIn, world, maps, navigation, settings);
        fleet.Changed += Refresh;
        OnDispose(() => fleet.Changed -= Refresh);
        Refresh();
    }

    public static PanelInfo Info(FleetService fleet, SignInService signIn, WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings) => new(
        PanelId, () => Strings.PanelFleet, Icons.Fleet, id => new FleetViewModel(id, fleet, signIn, world, maps, navigation, settings));

    [ObservableProperty]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    /// <summary>How many there are, or why there is no list.</summary>
    [ObservableProperty]
    public partial string News { get; private set; } = "";

    /// <summary>The player can do something about it where characters sign in.</summary>
    [ObservableProperty]
    public partial bool NeedsSignIn { get; private set; }

    public bool OnMap
    {
        get => _fleet.Look.OnMap;
        set => Change(_fleet.Look with { OnMap = value });
    }

    public bool Ships
    {
        get => _fleet.Look.Ships;
        set => Change(_fleet.Look with { Ships = value });
    }

    // A number box gives null while it is empty.
    public decimal? Names
    {
        get => _fleet.Look.Names;
        set
        {
            if (value is { } names)
            {
                Change(_fleet.Look with { Names = (int)Math.Clamp(names, FleetSettings.FewestNames, FleetSettings.MostNames) });
            }
        }
    }

    public static decimal FewestNames => FleetSettings.FewestNames;

    public static decimal MostNames => FleetSettings.MostNames;

    protected override IDisposable? Lease() => _world.Use(WorldParts.Fleet);

    [RelayCommand]
    private void OpenCharacters() => _navigation.ShowPanel(CharactersViewModel.PanelId);

    private void Change(FleetSettings look)
    {
        if (look != _fleet.Look)
        {
            _settings.Change(s => s with { Fleet = look });
            OnPropertyChanged(string.Empty);
        }
    }

    private void Refresh()
    {
        ImmutableArray<FleetMember> members = _fleet.Fleet?.Members ?? [];
        NeedsSignIn = !_signIn.MayReadFleet;
        News = NeedsSignIn ? Strings.FleetNeedsSignIn : _fleet.Fleet?.State switch
        {
            null => Strings.FleetWaiting,
            FleetState.None => Strings.FleetNone,
            FleetState.NotBoss => Strings.FleetNotBoss,
            _ => Strings.Format(Strings.FleetCount, members.Length, members.Select(member => member.System).Distinct().Count()),
        };
        Items =
        [
            .. members.Select(member => (member.System, IsOnMap: _maps.Data.Find(member.System) is not null, Name: _fleet.NameOf(member), Ship: _fleet.ShipOf(member)))
                .Select(member => (Member: member, Place: member.IsOnMap ? $"{_maps.Name(member.System)} · {_maps.Data[_maps.Data[member.System].Region].Name.In(_maps.Language)}" : _world.NameOf(member.System.Value) ?? Strings.PlaceUnknown))
                .OrderBy(row => row.Place, StringComparer.CurrentCulture).ThenBy(row => row.Member.Name, StringComparer.CurrentCulture)
                .Select(row => new Row(row.Member.Name, row.Place, _maps.Theme.Fleet, new RelayCommand(() => _navigation.ShowSystem(row.Member.System), () => row.Member.IsOnMap), row.Member.Ship.Length > 0 ? row.Member.Ship : null)),
        ];
    }
}
