using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The fights over sovereignty, those that run first, and who holds the region on the map.</summary>
public sealed partial class SovereigntyViewModel : PanelViewModel
{
    private const int SecondsBetweenLooks = 10;
    private static readonly SKColor Later = new(0xFF909AA6);

    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly Situation _situation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private RegionId? _region;
    private int _untilLook;

    public SovereigntyViewModel(string id, LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_world, _situation, _maps, _navigation, _settings, _services) = (world, situation, maps, navigation, settings, services);
        situation.StandingsChanged += Refresh;
        world.Changed += OnWorldChanged;
        live.Ticked += OnTicked;
        settings.Changed += OnSettingsChanged;
        OnDispose(() =>
        {
            situation.StandingsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
            live.Ticked -= OnTicked;
            settings.Changed -= OnSettingsChanged;
        });

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & (WorldParts.Campaigns | WorldParts.Sovereignty | WorldParts.Names)) != 0)
            {
                Refresh();
            }
        }

        void OnSettingsChanged(AppSettings before)
        {
            if (before.World?.FightsInRegion != settings.Current.World?.FightsInRegion)
            {
                Refresh();
            }
        }

        void OnTicked()
        {
            if (--_untilLook <= 0 || RegionInView != _region)
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services) => new(
        "sovereignty", () => Strings.PanelSovereignty, Icons.Sovereignty, id => new SovereigntyViewModel(id, live, world, situation, maps, navigation, settings, services));

    [ObservableProperty]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    [ObservableProperty]
    public partial string? Empty { get; private set; }

    /// <summary>Who holds the region on the map, in the colours that the ground has. Empty while the map shows several regions.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOwners))]
    public partial IReadOnlyList<Row> Owners { get; private set; } = [];

    /// <summary>Whose standings these are. Null if there is only one character.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    public bool HasOwners => Owners.Count > 0;

    [ObservableProperty]
    public partial string OwnersTitle { get; private set; } = "";

    private bool IsRegionOnly => _settings.Current.World?.FightsInRegion == true;

    private RegionId? RegionInView => _maps.Map(_maps.Active).RegionInView;

    protected override void OnShown() => Refresh();

    protected override IDisposable? Lease() => _world.Use(WorldParts.Campaigns | WorldParts.Sovereignty | WorldParts.Standings);

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(SovereigntyOptionsViewModel.PanelId);

    private void Refresh()
    {
        _untilLook = SecondsBetweenLooks;
        if (!IsShown)
        {
            return;
        }

        var now = _world.Now;
        _region = RegionInView;
        var all = _world.Campaigns?.Campaigns ?? [];
        Items = [.. all.Where(campaign => !IsRegionOnly || _region is not { } region || _maps.Data.Find(campaign.System)?.Region == region).OrderBy(campaign => campaign.Start).ThenBy(campaign => campaign.Id).Select(campaign => Make(campaign, now))];
        Empty = Items.Count > 0 ? null : !_world.HasInternet ? Strings.LensNoInternet : _world.Campaigns is null ? Strings.LensWaiting : all.IsEmpty ? Strings.NoCampaigns : Strings.FightsElsewhere;
        OwnersTitle = _region is { } shown ? Strings.Format(Strings.OwnersOf, _maps.Data[shown].Name.In(_maps.Language)) : "";
        Whose = WorldText.Whose(_situation);
        Owners = _region is not { } held ? []
            : [
                .. (_world.Sovereignty?.Claims.Values ?? []).Where(claim => (claim.Alliance is not null || claim.Faction is not null) && _maps.Data.Find(claim.System)?.Region == held)
                    .GroupBy(claim => (claim.Alliance, claim.Faction)).OrderByDescending(owner => owner.Count()).ThenBy(owner => owner.Key.Alliance?.Value ?? 0).Select(owner => Make([.. owner])),
            ];
    }

    private Row Make(IReadOnlyList<SystemClaim> claims)
    {
        // The capital, or else the system that comes first by name.
        var first = claims.OrderByDescending(claim => claim.IsCapital).ThenBy(claim => _maps.Name(claim.System), StringComparer.Ordinal).First();
        string name = WorldText.Owner(first, _maps, _world) ?? Strings.UnknownName;
        string? ticker = first.Alliance is { } id ? _world.TickerOf(id) : null;
        string own = first.Alliance is not null && _situation.Standings is { } standings ? $"{Strings.GroundStandings}: {WorldText.Of(Standings.LevelOf(standings.Of(first.Alliance, null)))}" : "";
        string others = first.Alliance is null ? "" : WorldText.Disagreeing(_situation, first.Alliance, null);
        return new Row(
            ticker is null ? name : $"[{ticker}] {name}", string.Join('\n', new[] { own, others }.Where(text => text.Length > 0)),
            LensColours.OfOwner(first.Alliance?.Value ?? first.Faction!.Value.Value), new RelayCommand(() => _navigation.ShowSystem(first.System)), Strings.Format(Strings.SystemCount, claims.Count),
            first.Alliance is null ? null : Strings.OpenZKillboard,
            first.Alliance is { } alliance ? new AsyncRelayCommand(() => _services.OpenAsync(new Uri($"https://zkillboard.com/alliance/{alliance.Value}/"))) : null,
            PickName: Strings.PickOwner, Pick: new RelayCommand(() => _maps.PickOwner(first.Alliance?.Value ?? first.Faction!.Value.Value)));
    }

    private Row Make(Campaign campaign, DateTimeOffset now)
    {
        bool runs = campaign.HasStarted(now);
        string region = _maps.Data.Find(campaign.System) is { } system ? _maps.Data[system.Region].Name.In(_maps.Language) : "";
        string defender = campaign.Defender is { } alliance ? _world.NameOf(alliance) ?? Strings.UnknownName : Strings.UnknownName;
        return new Row(
            $"{_maps.Name(campaign.System)} · {WorldText.Of(campaign.Kind)}", $"{WorldText.State(campaign, now)}\n{Strings.Format(Strings.Defender, defender)}",
            runs ? LensColours.Now : campaign.Start - now <= SystemClaim.SoonIs ? LensColours.Soon : Later,
            new RelayCommand(() => _navigation.ShowSystem(campaign.System)), region, Progress: runs ? campaign.DefenderScore : null);
    }
}
