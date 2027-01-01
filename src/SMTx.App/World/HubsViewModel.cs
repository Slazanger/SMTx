using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.Core.Maps;
using SMTx.Core.Sovereignty;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The Sovereignty Hub upgrades that the player collected, and the list for one system to edit by hand.</summary>
public sealed partial class HubsViewModel : PanelViewModel
{
    public const string PanelId = "hubs";

    private readonly ScanService _scans;
    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SystemActions _actions;
    private SystemId? _shown;

    public HubsViewModel(string id, ScanService scans, WorldData world, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_scans, _world, _maps, _navigation, _actions) = (scans, world, maps, navigation, actions);
        scans.Changed += Refresh;
        world.Hubs.Changed += OnHubsChanged;
        navigation.SelectionChanged += Refresh;
        OnDispose(() =>
        {
            scans.Changed -= Refresh;
            world.Hubs.Changed -= OnHubsChanged;
            navigation.SelectionChanged -= Refresh;
        });
        OnHubsChanged();
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelHubs, Icons.Hubs, id => new HubsViewModel(id, app.Scans, app.World, app.Maps, app.Navigation, actions));

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasSystem { get; private set; }

    [ObservableProperty]
    public partial string? News { get; private set; }

    /// <summary>The selected system's upgrades, one per line, to edit by hand.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    [RelayCommand]
    private Task Paste() => _scans.PasteAsync();

    /// <summary>Saves what the player typed.</summary>
    [RelayCommand]
    private void Save()
    {
        if (_shown is not { } system)
        {
            return;
        }

        var found = HubText.Read(Text, _scans.Names);
        if (!found.Unknown.IsEmpty)
        {
            News = Strings.Format(Strings.HubsNotRead, string.Join(", ", found.Unknown));
        }
        else
        {
            _world.Hubs.Put(found.Systems.IsEmpty || !found.Loose.IsEmpty ? found.Systems.SetItem(system, found.Loose) : found.Systems);
            News = null;
        }
    }

    [RelayCommand]
    private Task CopyAll() => _actions.CopyAsync(HubText.Write(Known.Select(system => (_maps.Data[system.Key].Name.English, system.Value)).OrderBy(system => system.English, StringComparer.Ordinal)), Strings.PanelHubs);

    [RelayCommand]
    private void ClearAll() => _world.Hubs.Put([.. _world.Hubs.Systems.Keys.Select(system => new KeyValuePair<SystemId, System.Collections.Immutable.ImmutableArray<HubUpgrade>>(system, []))]);

    /// <summary>The systems with upgrades that are on the map.</summary>
    private IEnumerable<KeyValuePair<SystemId, System.Collections.Immutable.ImmutableArray<HubUpgrade>>> Known => _world.Hubs.Systems.Where(system => _maps.Data.Find(system.Key) is not null);

    private void OnHubsChanged()
    {
        Items =
        [
            .. Known.Select(system => (Id: system.Key, Name: _maps.Name(system.Key), Region: _maps.Data[_maps.Data[system.Key].Region].Name.In(_maps.Language), Upgrades: system.Value))
                .OrderBy(system => system.Region, StringComparer.CurrentCulture).ThenBy(system => system.Name, StringComparer.CurrentCulture)
                .Select(system => new Row(system.Name, string.Join('\n', system.Upgrades.Select(WorldText.Of)), ValueColours.Of(ValueKind.Upgrades, 1), new RelayCommand(() => _navigation.ShowSystem(system.Id)), system.Region,
                    Strings.Remove, new RelayCommand(() => _world.Hubs.Put([new(system.Id, [])])))),
        ];
        _shown = null;
        Refresh();
    }

    private void Refresh()
    {
        News = _world.Hubs.Problem ?? _scans.News;
        if (_shown is null || _shown != _navigation.Selected)
        {
            _shown = _navigation.Selected;
            HasSystem = _shown is not null;
            Title = _shown is { } system ? _maps.Name(system) : Strings.NoSystem;
            Text = _shown is { } chosen ? HubText.Write([("", _world.Hubs.Of(chosen))]).Trim() : "";
        }
    }
}
