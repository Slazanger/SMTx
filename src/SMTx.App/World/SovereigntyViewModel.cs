using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Sovereignty;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The fights over sovereignty: those that run first, then those that start next.</summary>
public sealed partial class SovereigntyViewModel : PanelViewModel
{
    private const int SecondsBetweenLooks = 10;
    private static readonly SKColor Later = new(0xFF909AA6);

    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private int _untilLook;

    public SovereigntyViewModel(string id, LiveData live, WorldData world, MapWorkspace maps, Navigation navigation)
        : base(id)
    {
        (_world, _maps, _navigation) = (world, maps, navigation);
        world.Changed += OnWorldChanged;
        live.Ticked += OnTicked;
        OnDispose(() =>
        {
            world.Changed -= OnWorldChanged;
            live.Ticked -= OnTicked;
        });

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & (WorldParts.Campaigns | WorldParts.Names)) != 0)
            {
                Refresh();
            }
        }

        void OnTicked()
        {
            if (--_untilLook <= 0)
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(LiveData live, WorldData world, MapWorkspace maps, Navigation navigation) => new(
        "sovereignty", () => Strings.PanelSovereignty, Icons.Sovereignty, id => new SovereigntyViewModel(id, live, world, maps, navigation));

    [ObservableProperty]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    [ObservableProperty]
    public partial string? Empty { get; private set; }

    protected override void OnShown() => Refresh();

    protected override IDisposable? Lease() => _world.Use(WorldParts.Campaigns);

    private void Refresh()
    {
        _untilLook = SecondsBetweenLooks;
        if (!IsShown)
        {
            return;
        }

        var now = _world.Now;
        Items = [.. (_world.Campaigns?.Campaigns ?? []).OrderBy(campaign => campaign.Start).ThenBy(campaign => campaign.Id).Select(campaign => Make(campaign, now))];
        Empty = Items.Count > 0 ? null : !_world.HasInternet ? Strings.LensNoInternet : _world.Campaigns is null ? Strings.LensWaiting : Strings.NoCampaigns;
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
