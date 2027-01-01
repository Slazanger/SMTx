using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The area whose sov campaigns are listed.</summary>
/// <param name="IsOnMap">The region on the map, whichever that is.</param>
/// <param name="Id">A specific region. Null for all.</param>
public readonly record struct TimerRegion(bool IsOnMap, RegionId? Id);

/// <summary>The sov campaigns.</summary>
public sealed partial class SovereigntyTimers : ObservableObject
{
    /// <summary>The number of timers in the overview: the least and the most, whatever the room, and the default until the view has measured it.</summary>
    private const int MinNext = 3, MaxNext = 12, DefaultNext = 5;

    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private RegionId? _region;

    // All campaigns, regardless of the filters.
    private IReadOnlyList<TimerItem> _all = [];

    // Filters last until the app is closed. Only the one for the region on the map is saved, as an option.
    private RegionId? _onlyRegion;
    private CampaignKind? _onlyStructure;
    private AllianceId? _onlyDefender;
    private int? _onlyHours;

    private int _nextCount = DefaultNext;

    internal SovereigntyTimers(WorldData world, LiveSituation situation, MapWorkspace maps, Navigation navigation, SettingsService settings)
    {
        (_world, _situation, _maps, _navigation, _settings) = (world, situation, maps, navigation, settings);
        Orders =
        [
            new(TimerOrder.Soonest, Strings.SortSoonest), new(TimerOrder.Latest, Strings.SortLatest), new(TimerOrder.Region, Strings.SortRegion),
            new(TimerOrder.Defender, Strings.SortDefender), new(TimerOrder.Structure, Strings.SortStructure),
        ];
        Times = [new(null, Strings.AnyTime), .. new[] { 1, 6, 24 }.Select(hours => new Choice<int?>(hours, Strings.Format(Strings.WithinHours, hours)))];
        MakeChoices();
    }

    /// <summary>The campaigns that match the filters, in the chosen order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TimerItem> Items { get; private set; } = [];

    /// <summary>Why no campaigns are listed. Null if any are.</summary>
    [ObservableProperty]
    public partial string? Empty { get; private set; }

    /// <summary>The first few campaigns, for the overview. The only filter that applies here is the option for the region on the map.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TimerItem> Next { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoNext { get; private set; }

    [ObservableProperty]
    public partial string AllText { get; private set; } = "";

    /// <summary>The number of timers that fit in the overview. Set by the view.</summary>
    public int NextCount
    {
        get => _nextCount;
        set
        {
            int count = Math.Clamp(value, MinNext, MaxNext);
            if (count != _nextCount)
            {
                _nextCount = count;
                Filter();
            }
        }
    }

    public IReadOnlyList<Choice<TimerOrder>> Orders { get; }

    public Choice<TimerOrder> Order
    {
        get => Orders.FirstOrDefault(choice => choice.Value == Saved.Order) ?? Orders[0];
        set
        {
            if (value is not null && value.Value != Saved.Order)
            {
                _settings.Change(s => s with { Sovereignty = Saved with { Order = value.Value } });
                OnPropertyChanged();
                Filter();
            }
        }
    }

    // The choices are based on the campaigns. A drop-down briefly sets null when its choices change.
    [ObservableProperty]
    public partial IReadOnlyList<Choice<TimerRegion>> Regions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Choice<CampaignKind?>> Structures { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<DefenderChoice> Defenders { get; private set; } = [];

    public IReadOnlyList<Choice<int?>> Times { get; }

    public Choice<TimerRegion> Region
    {
        get => Regions.FirstOrDefault(choice => choice.Value == (IsRegionOnly ? new(true, null) : new(false, _onlyRegion))) ?? Regions[0];
        set
        {
            if (value is not null && value != Region)
            {
                _onlyRegion = value.Value.Id;
                SetRegionOnly(value.Value.IsOnMap);
                OnFiltersChanged();
            }
        }
    }

    public Choice<CampaignKind?> Structure
    {
        get => Structures.FirstOrDefault(choice => choice.Value == _onlyStructure) ?? Structures[0];
        set
        {
            if (value is not null && value.Value != _onlyStructure)
            {
                _onlyStructure = value.Value;
                OnFiltersChanged();
            }
        }
    }

    public DefenderChoice Defender
    {
        get => Defenders.FirstOrDefault(choice => choice.Value == _onlyDefender) ?? Defenders[0];
        set
        {
            if (value is not null && value.Value != _onlyDefender)
            {
                _onlyDefender = value.Value;
                OnFiltersChanged();
            }
        }
    }

    /// <summary>Limits the list to campaigns that start soon enough. Active ones always match.</summary>
    public Choice<int?> Time
    {
        get => Times.FirstOrDefault(choice => choice.Value == _onlyHours) ?? Times[0];
        set
        {
            if (value is not null && value.Value != _onlyHours)
            {
                _onlyHours = value.Value;
                OnFiltersChanged();
            }
        }
    }

    public bool HasFilters => IsRegionOnly || HasOwnFilters;

    private bool HasOwnFilters => (!IsRegionOnly && _onlyRegion is not null) || _onlyStructure is not null || _onlyDefender is not null || _onlyHours is not null;

    private SovereigntySettings Saved => _settings.Current.Sovereignty;

    private bool IsRegionOnly => _settings.Current.World.FightsInRegion;

    /// <param name="region">The region on the map. Null while the map shows several.</param>
    internal void Refresh(RegionId? region)
    {
        _region = region;
        var before = _all.ToDictionary(timer => timer.Facts);
        _all =
        [
            .. (_world.Campaigns?.Campaigns ?? []).OrderBy(campaign => campaign.Start).ThenBy(campaign => campaign.Id).Select(FactsOf)
                .Select(facts => before.GetValueOrDefault(facts) ?? new TimerItem(facts, new RelayCommand(() => _navigation.ShowSystem(facts.Campaign.System)), _world.Now)),
        ];
        UpdateTime();
        MakeChoices();
        Filter();
    }

    /// <summary>Called when the option for the region on the map has changed.</summary>
    internal void NotifyRegionChanged()
    {
        OnPropertyChanged(nameof(Region));
        OnPropertyChanged(nameof(HasFilters));
    }

    /// <summary>Clears the player's own filters, but leaves the option as it is.</summary>
    internal void ForgetFilters()
    {
        (_onlyRegion, _onlyStructure, _onlyDefender, _onlyHours) = (null, null, null, null);
        OnFiltersChanged();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        (_onlyRegion, _onlyStructure, _onlyDefender, _onlyHours) = (null, null, null, null);
        SetRegionOnly(false);
        OnFiltersChanged();
    }

    private void SetRegionOnly(bool value)
    {
        if (value != IsRegionOnly)
        {
            _settings.Change(s => s with { World = s.World with { FightsInRegion = value } });
        }
    }

    private void OnFiltersChanged()
    {
        OnPropertyChanged(nameof(Region));
        OnPropertyChanged(nameof(Structure));
        OnPropertyChanged(nameof(Defender));
        OnPropertyChanged(nameof(Time));
        OnPropertyChanged(nameof(HasFilters));
        Filter();
    }

    internal void UpdateTime()
    {
        var now = _world.Now;
        foreach (var timer in _all)
        {
            timer.Update(now);
        }
    }

    private TimerFacts FactsOf(Campaign campaign) => new(
        campaign, _maps.Name(campaign.System), WorldText.Of(campaign.Kind), RegionOf(campaign) is { } region ? NameOf(region) : "",
        _world.NameOf(campaign.Defender) ?? Strings.UnknownName, NameMark.Of(_situation, campaign.Defender, _world.NameOf(campaign.Defender)));

    private RegionId? RegionOf(Campaign campaign) => _maps.Data.Find(campaign.System)?.Region;

    private string NameOf(RegionId region) => _maps.Data[region].Name.In(_maps.Language);

    /// <summary>The choices in the filters: values that occur in the campaigns, and the ones currently chosen.</summary>
    private void MakeChoices()
    {
        var fights = _all.Select(timer => timer.Facts.Campaign).ToList();
        var regions = Lists.Keep(Regions,
        [
            new(new(false, null), Strings.AnyRegion), new(new(true, null), Strings.KillsInRegion),
            .. Sorted(fights.Select(RegionOf).Append(_onlyRegion).OfType<RegionId>().Distinct().Select(region => new Choice<TimerRegion>(new(false, region), NameOf(region)))),
        ]);
        var structures = Lists.Keep(Structures,
            [new(null, Strings.AnyStructure), .. Sorted(fights.Select(fight => (CampaignKind?)fight.Kind).Append(_onlyStructure).OfType<CampaignKind>().Distinct().Select(kind => new Choice<CampaignKind?>(kind, WorldText.Of(kind))))]);
        var defenders = Lists.Keep(Defenders,
            [new(null, Strings.AnyDefender), .. Sorted(fights.Select(fight => fight.Defender).Append(_onlyDefender).OfType<AllianceId>().Distinct().Select(alliance => new Choice<AllianceId?>(alliance, _world.NameOf(alliance) ?? Strings.UnknownName)))
                .Select(choice => new DefenderChoice(choice.Value, choice.Name, NameMark.Of(_situation, choice.Value, choice.Name)))]);
        bool isSame = regions == Regions && structures == Structures && defenders == Defenders;
        (Regions, Structures, Defenders) = (regions, structures, defenders);
        if (!isSame)
        {
            OnPropertyChanged(nameof(Region));
            OnPropertyChanged(nameof(Structure));
            OnPropertyChanged(nameof(Defender));
        }

        static IEnumerable<Choice<T>> Sorted<T>(IEnumerable<Choice<T>> choices) => choices.OrderBy(choice => choice.Name, Lists.ByText);
    }

    private void Filter()
    {
        var now = _world.Now;
        List<TimerItem> here = [.. _all.Where(timer => !IsRegionOnly || _region is not { } region || RegionOf(timer.Facts.Campaign) == region)];
        Next = Lists.Keep(Next, [.. here.Take(NextCount)]);
        AllText = Strings.Format(Strings.ShowAllCount, here.Count);
        NoNext = WhyNone(here.Count, hasOwnFilters: false);

        // The sort is stable, and the campaigns arrive sorted by soonest first.
        var shown = here.Where(timer => timer.Facts.Campaign is var fight
            && (IsRegionOnly || _onlyRegion is null || RegionOf(fight) == _onlyRegion)
            && (_onlyStructure is null || fight.Kind == _onlyStructure)
            && (_onlyDefender is null || fight.Defender == _onlyDefender)
            && (_onlyHours is not { } hours || fight.Start - now <= TimeSpan.FromHours(hours)));
        Items = Lists.Keep(Items, [.. Order.Value switch
        {
            TimerOrder.Latest => shown.OrderByDescending(timer => timer.Facts.Campaign.Start),
            TimerOrder.Region => ByText(shown, facts => facts.Region),
            TimerOrder.Defender => ByText(shown, facts => facts.Defender),
            TimerOrder.Structure => ByText(shown, facts => facts.Structure),
            _ => shown,
        }]);
        Empty = WhyNone(Items.Count, HasOwnFilters);

        static IEnumerable<TimerItem> ByText(IEnumerable<TimerItem> timers, Func<TimerFacts, string> text) =>
            timers.OrderBy(timer => text(timer.Facts), Lists.ByText);
    }

    private string? WhyNone(int count, bool hasOwnFilters) => count > 0 ? null
        : !_world.HasInternet ? Strings.ValueNoInternet
        : _world.Campaigns is null ? Strings.ValueWaiting
        : _all.Count == 0 ? Strings.NoCampaigns
        : hasOwnFilters ? Strings.TimersAllHidden
        : Strings.FightsElsewhere;
}
