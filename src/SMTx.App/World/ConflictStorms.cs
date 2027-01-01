using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The nullsec storms, with filters and a sort order.</summary>
public sealed partial class ConflictStorms : ConflictPart
{
    private readonly SettingsService _settings;
    private IReadOnlyList<StormItem> _all = [];

    // Filters last until the app is closed.
    private RegionId? _onlyRegion;
    private StormKind? _onlyKind;

    public ConflictStorms(WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings)
        : base(ConflictTab.Storms, WorldParts.Storms, world, maps, navigation)
    {
        _settings = settings;
        Orders =
        [
            new(StormOrder.Longest, Strings.SortLongestThere), new(StormOrder.Newest, Strings.SortNewestThere), new(StormOrder.System, Strings.SortSystem),
            new(StormOrder.Region, Strings.SortRegion), new(StormOrder.Kind, Strings.SortKind),
        ];
        Kinds = [new(null, Strings.AnyKind), .. Enum.GetValues<StormKind>().Select(kind => new Choice<StormKind?>(kind, WorldText.NameOf(kind)))];
        MakeChoices();
    }

    /// <summary>The storms that match the filters, in the chosen order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Selected))]
    public partial IReadOnlyList<StormItem> Items { get; private set; } = [];

    [ObservableProperty]
    public partial string? None { get; private set; }

    /// <summary>The first listed storm in the selected system. Null if there is none.</summary>
    public StormItem? Selected => Items.FirstOrDefault(storm => storm.System == Navigation.Selected);

    public IReadOnlyList<Choice<StormOrder>> Orders { get; }

    public Choice<StormOrder> Order
    {
        get => Orders.FirstOrDefault(choice => choice.Value == Saved.Storms) ?? Orders[0];
        set
        {
            if (value is not null && value.Value != Saved.Storms)
            {
                _settings.Change(s => s with { Conflicts = Saved with { Storms = value.Value } });
                OnPropertyChanged();
                Filter();
            }
        }
    }

    // A drop-down briefly sets null when its choices change.
    [ObservableProperty]
    public partial IReadOnlyList<Choice<RegionId?>> Regions { get; private set; } = [];

    public Choice<RegionId?> Region
    {
        get => Regions.FirstOrDefault(choice => choice.Value == _onlyRegion) ?? Regions[0];
        set
        {
            if (value is not null && value.Value != _onlyRegion)
            {
                _onlyRegion = value.Value;
                OnFiltersChanged();
            }
        }
    }

    public IReadOnlyList<Choice<StormKind?>> Kinds { get; }

    public Choice<StormKind?> Kind
    {
        get => Kinds.FirstOrDefault(choice => choice.Value == _onlyKind) ?? Kinds[0];
        set
        {
            if (value is not null && value.Value != _onlyKind)
            {
                _onlyKind = value.Value;
                OnFiltersChanged();
            }
        }
    }

    public bool HasFilters => _onlyRegion is not null || _onlyKind is not null;

    public override IReadOnlyList<ConflictItem> All => _all;

    public override bool IsUnknown => World.Storms is null;

    private ConflictSettings Saved => _settings.Current.Conflicts;

    public override void Refresh()
    {
        _all = KeepItems(_all, (World.Storms?.Storms ?? []).Select(Make));
        UpdateTime();
        MakeChoices();
        Filter();
    }

    public override void UpdateTime()
    {
        var now = World.Now;
        foreach (var storm in _all)
        {
            storm.Update(now);
        }
    }

    /// <summary>Called when another system is selected.</summary>
    public void NotifySelectedChanged() => OnPropertyChanged(nameof(Selected));

    public override ConflictSummary Summarise() => Summarise(Strings.Storms, Icons.Storm, "conflict-storm", _all.Count, _all.Count > 0 ? null : Missing,
        Counts(_all.CountBy(storm => storm.Storm.Kind).OrderBy(kind => kind.Key).Select(kind => (WorldText.NameOf(kind.Key), kind.Value))));

    public override MapLook Highlight(MapLook look) => look with { Background = BackgroundKind.Storms };

    public override MapLook EndHighlight(MapLook look, MapLook before) => look with { Background = before.Background };

    [RelayCommand]
    private void ClearFilters()
    {
        (_onlyRegion, _onlyKind) = (null, null);
        OnFiltersChanged();
    }

    private void OnFiltersChanged()
    {
        OnPropertyChanged(nameof(Region));
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(HasFilters));
        Filter();
    }

    /// <summary>The choices in the filter: regions that have storms, and the one currently chosen.</summary>
    private void MakeChoices()
    {
        var regions = Lists.Keep(Regions,
        [
            new(null, Strings.AnyRegion),
            .. _all.Select(storm => Maps.Data.Find(storm.System)?.Region).Append(_onlyRegion).OfType<RegionId>().Distinct()
                .Select(region => new Choice<RegionId?>(region, Maps.Data[region].Name.In(Maps.Language))).OrderBy(choice => choice.Name, Lists.ByText),
        ]);
        if (regions != Regions)
        {
            Regions = regions;
            OnPropertyChanged(nameof(Region));
        }
    }

    private void Filter()
    {
        var shown = _all.Where(storm => (_onlyKind is null || storm.Storm.Kind == _onlyKind) && (_onlyRegion is null || Maps.Data.Find(storm.System)?.Region == _onlyRegion))
            .OrderBy(storm => storm.Storm.Since);
        Items = Lists.Keep(Items, [.. Order.Value switch
        {
            StormOrder.Newest => shown.OrderByDescending(storm => storm.Storm.Since),
            StormOrder.System => shown.OrderBy(storm => storm.Name, Lists.ByText),
            StormOrder.Region => shown.OrderBy(storm => storm.Region, Lists.ByText),
            StormOrder.Kind => shown.OrderBy(storm => storm.Kind, Lists.ByText),
            _ => shown,
        }]);
        None = Items.Count > 0 ? null : _all.Count > 0 ? Strings.ConflictsAllHidden : Missing;
    }

    private StormItem Make(Storm storm) => new(storm, World.Now)
    {
        Name = Maps.Name(storm.Center),
        Region = RegionOf(storm.Center),
        Show = new RelayCommand(() => Navigation.ShowSystem(storm.Center)),
        ShowRegion = ShowRegionOf(storm.Center),
    };
}
