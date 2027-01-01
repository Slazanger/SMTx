using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Who holds the region on the map. One owner at a time can be highlighted there.</summary>
public sealed partial class SovereigntyOwners : ObservableObject
{
    /// <summary>The number of owners in the overview.</summary>
    private const int MaxInOverview = 5;

    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly MapWorkspace _maps;
    private readonly SettingsService _settings;
    private readonly RegionOwners _owners;
    private RegionId? _region;

    // The filter lasts until the app is closed.
    private StandingLevel? _onlyStanding;
    private long? _selected;
    private bool _isChangingOwners;

    internal SovereigntyOwners(WorldData world, LiveSituation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
    {
        (_world, _situation, _maps, _settings, _owners) = (world, situation, maps, settings, new RegionOwners(world, maps, situation, navigation, services));
        Orders =
        [
            new(OwnerOrder.MostSystems, Strings.SortMostSystems), new(OwnerOrder.FewestSystems, Strings.SortFewestSystems), new(OwnerOrder.Name, Strings.SortOwnerName),
            new(OwnerOrder.Standings, Strings.SortStandings),
        ];
        StandingChoices = [new(null, Strings.AnyStanding), .. Enum.GetValues<StandingLevel>().Reverse().Select(level => new Choice<StandingLevel?>(level, WorldText.Of(level)))];
    }

    /// <summary>The region on the map. Null while the map shows several.</summary>
    [ObservableProperty]
    public partial string? RegionName { get; private set; }

    /// <summary>Everybody who holds systems in the region on the map, most systems first. Empty while the map shows several regions.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAny), nameof(AllText), nameof(AllianceText))]
    public partial IReadOnlyList<OwnerItem> All { get; private set; } = [];

    /// <summary>The owners that match the filter, in the chosen order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OwnerItem> Shown { get; private set; } = [];

    /// <summary>Some standings are known, so there is something to filter by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter))]
    public partial bool HasStandings { get; private set; }

    /// <summary>Why no owners are listed. Null if any are, or if nobody holds anything.</summary>
    [ObservableProperty]
    public partial string? Missing { get; private set; }

    /// <summary>Says that the filter hides all owners. Null if it does not.</summary>
    [ObservableProperty]
    public partial string? AllHidden { get; private set; }

    /// <summary>The number of systems without a known owner: nobody holds them, or the server does not say. Null if there are none.</summary>
    [ObservableProperty]
    public partial string? Unclaimed { get; private set; }

    /// <summary>Whose standings are shown. Null if there are none.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    public bool HasAny => All.Count > 0;

    /// <summary>The owners with the most systems, for the overview. These are the same items as in <see cref="All"/>.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OwnerItem> Top { get; private set; } = [];

    /// <summary>The number of systems in the region with a known owner.</summary>
    [ObservableProperty]
    public partial string HeldText { get; private set; } = "";

    public string AllText => Strings.Format(Strings.ShowAllCount, All.Count);

    /// <summary>Factions do not count as alliances.</summary>
    public string AllianceText => Strings.Format(Strings.AllianceCount, All.Count(owner => owner.HasOpen));

    /// <summary>The number of systems in the region, including those that nobody holds.</summary>
    [ObservableProperty]
    public partial string SystemText { get; private set; } = "";

    public IReadOnlyList<Choice<OwnerOrder>> Orders { get; }

    public Choice<OwnerOrder> Order
    {
        get => Orders.FirstOrDefault(choice => choice.Value == Saved.Owners) ?? Orders[0];
        set
        {
            if (value is not null && value.Value != Saved.Owners)
            {
                _settings.Change(s => s with { Sovereignty = Saved with { Owners = value.Value } });
                OnPropertyChanged();
                FilterOwners();
            }
        }
    }

    public IReadOnlyList<Choice<StandingLevel?>> StandingChoices { get; }

    public Choice<StandingLevel?> OnlyStanding
    {
        get => StandingChoices.FirstOrDefault(choice => choice.Value == _onlyStanding) ?? StandingChoices[0];
        set
        {
            if (value is not null && value.Value != _onlyStanding)
            {
                _onlyStanding = value.Value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasFilter));
                FilterOwners();
            }
        }
    }

    public bool HasFilter => HasStandings && _onlyStanding is not null;

    /// <summary>The owner highlighted on maps that show owners. The selection is kept when the list changes.</summary>
    public OwnerItem? Selected
    {
        get => Shown.FirstOrDefault(owner => owner.Facts.Id == _selected);
        set
        {
            // A list briefly sets null when its rows are replaced.
            if (!_isChangingOwners && value?.Facts.Id != _selected)
            {
                Select(value?.Facts.Id);
            }
        }
    }

    /// <summary>The selected owner in the overview. Also null if they are not among the top owners.</summary>
    public OwnerItem? SelectedTop
    {
        get => Top.FirstOrDefault(owner => owner.Facts.Id == _selected);
        set
        {
            if (value != SelectedTop)
            {
                Selected = value;
            }
        }
    }

    private SovereigntySettings Saved => _settings.Current.Sovereignty;

    internal void Refresh(RegionId? region)
    {
        Whose = WorldText.Whose(_situation) ?? (_situation is { StandingsCharacter: { } judge, Standings: not null } ? Strings.Format(Strings.StandingsOf, judge) : null);
        _region = region;
        if (region is not { } shown)
        {
            (RegionName, Title, SystemText, HeldText, Unclaimed) = (null, "", "", "", null);
            ShowOwners([]);
            return;
        }

        RegionName = _maps.Data[shown].Name.In(_maps.Language);
        Title = Strings.Format(Strings.OwnersOf, RegionName);
        SystemText = Strings.Format(Strings.SystemCount, _owners.SystemsIn(shown));
        HeldText = _owners.HeldText(shown);
        Unclaimed = _owners.Unclaimed(shown);
        ShowOwners(_owners.Make(shown, All, ToggleHighlight));
    }

    /// <summary>Called when the panel becomes visible.</summary>
    internal void Show()
    {
        if (_maps.HighlightedOwner is null)
        {
            _maps.HighlightOwner(_selected);
        }
        else
        {
            ForgetOther();
        }
    }

    /// <summary>Another owner may have been highlighted from a map's legend or another panel.</summary>
    internal void ForgetOther()
    {
        if (_selected is not null && _maps.HighlightedOwner != _selected)
        {
            Forget();
        }
    }

    private void ShowOwners(IReadOnlyList<OwnerItem> owners)
    {
        All = Lists.Keep(All, owners);
        _isChangingOwners = true;
        Top = Lists.Keep(Top, [.. All.Take(MaxInOverview)]);
        _isChangingOwners = false;
        OnPropertyChanged(nameof(SelectedTop));
        HasStandings = All.Any(owner => owner.Facts.Level is not null);
        FilterOwners();

        // An owner who is not in this region is not highlighted on the map either.
        if (_selected is not null && All.All(owner => owner.Facts.Id != _selected))
        {
            Select(null);
        }
    }

    private void FilterOwners()
    {
        var shown = All.Where(owner => !HasFilter || owner.Facts.Level == _onlyStanding);
        var sorted = Lists.Keep(Shown, [.. Order.Value switch
        {
            OwnerOrder.FewestSystems => shown.OrderBy(owner => owner.Facts.Count),
            OwnerOrder.Name => shown.OrderBy(owner => owner.Facts.Name, Lists.ByText),
            OwnerOrder.Standings => shown.OrderByDescending(owner => owner.Facts.Level is null ? double.NegativeInfinity : owner.Facts.Standing ?? 0),
            _ => shown,
        }]);
        if (sorted != Shown)
        {
            _isChangingOwners = true;
            Shown = sorted;
            _isChangingOwners = false;
            OnPropertyChanged(nameof(Selected));
        }

        Missing = _region is null ? Strings.OwnersNoRegion
            : _world.Sovereignty is null ? WorldText.WhyUnknown(_world)
            : null;
        AllHidden = All.Count > 0 && Shown.Count == 0 ? Strings.OwnersAllHidden : null;
    }

    private void Select(long? owner)
    {
        if (owner is null)
        {
            EndHighlight();
        }

        _selected = owner;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(SelectedTop));
        if (owner is not null)
        {
            _maps.HighlightOwner(owner);
        }
    }

    /// <summary>Clears the selection here. The owner highlighted on the map was chosen elsewhere, and stays highlighted.</summary>
    private void Forget()
    {
        _selected = null;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(SelectedTop));
    }

    internal void EndHighlight()
    {
        if (_selected is not null && _maps.HighlightedOwner == _selected)
        {
            _maps.HighlightOwner(null);
        }
    }

    /// <summary>Makes sure that the map highlights this owner, or turns the highlight off if it already does.</summary>
    private void ToggleHighlight(long owner)
    {
        if (_selected == owner && _maps.PickedOwner is null && _maps.LookOf(_maps.Active).ShowsOwners)
        {
            Select(null);
            return;
        }

        Select(owner);
        _maps.HighlightOwner(owner, show: true);
    }
}
