using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Where EVE itself makes trouble: incursions, insurgencies, faction warfare and storms.</summary>
public sealed partial class ConflictsViewModel : PanelViewModel
{
    private const WorldParts Parts = WorldParts.Incursions | WorldParts.Insurgencies | WorldParts.War | WorldParts.Storms;
    private const int MostContested = 15, LastStage = 5;

    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;

    public ConflictsViewModel(string id, WorldData world, MapWorkspace maps, Navigation navigation)
        : base(id)
    {
        (_world, _maps, _navigation) = (world, maps, navigation);
        world.Changed += OnWorldChanged;
        OnDispose(() => world.Changed -= OnWorldChanged);

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & Parts) != 0)
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(WorldData world, MapWorkspace maps, Navigation navigation) => new(
        "conflicts", () => Strings.PanelConflicts, Icons.Conflicts, id => new ConflictsViewModel(id, world, maps, navigation));

    [ObservableProperty]
    public partial IReadOnlyList<Row> Incursions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Row> Insurgencies { get; private set; } = [];

    /// <summary>How the four militias stand.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Row> Militias { get; private set; } = [];

    /// <summary>The systems that change hands next.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Row> Contested { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Row> Storms { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoStorms { get; private set; }

    [ObservableProperty]
    public partial string? NoIncursions { get; private set; }

    [ObservableProperty]
    public partial string? NoInsurgencies { get; private set; }

    [ObservableProperty]
    public partial string? NoWar { get; private set; }

    protected override void OnShown() => Refresh();

    protected override IDisposable? Lease() => _world.Use(Parts);

    private void Refresh()
    {
        if (!IsShown)
        {
            return;
        }

        Incursions = [.. (_world.Incursions?.Incursions ?? []).OrderByDescending(incursion => incursion.Influence).Select(Make)];
        Insurgencies = [.. (_world.Insurgencies?.Insurgencies ?? []).Select(Make)];
        var war = _world.War?.Systems.Values ?? [];
        Militias = [.. war.GroupBy(system => system.Occupier).OrderByDescending(side => side.Count()).Select(side => new Row(
            _maps.Name(side.Key), Strings.Format(Strings.MilitiaSays, side.Count(), side.Count(system => system.Position == WarPosition.Frontline), side.Count(system => system.Owner != system.Occupier)),
            LensColours.OfFaction(side.Key), new RelayCommand(() => Show(side.OrderByDescending(system => system.Progress).First()))))];
        Contested = [.. war.Where(system => system.Points > 0).OrderByDescending(system => system.Progress).Take(MostContested).Select(system => new Row(
            _maps.Name(system.System), $"{Strings.Format(Strings.WarProgress, WorldText.Percent(system.Progress))} · {_maps.Name(system.Occupier)}",
            LensColours.OfFaction(system.Occupier), new RelayCommand(() => Show(system)), system.Contest == Contest.Vulnerable ? Strings.WarVulnerable : WorldText.Of(system.Position), Progress: system.Progress))];
        Storms = [.. (_world.Storms?.Storms ?? []).Select(storm => new Row(
            $"{_maps.Name(storm.Center)} · {RegionOf(storm.Center)}", WorldText.Of(storm.Kind), LensColours.OfStorm(storm.Kind), new RelayCommand(() => _navigation.ShowSystem(storm.Center)),
            Strings.Format(Strings.StormSince, WorldText.Length(_world.Now - storm.Since))))];
        NoStorms = Storms.Count > 0 ? null : Missing(_world.Storms is null);
        NoIncursions = Incursions.Count > 0 ? null : Missing(_world.Incursions is null);
        NoInsurgencies = Insurgencies.Count > 0 ? null : Missing(_world.Insurgencies is null);
        NoWar = Militias.Count > 0 ? null : Missing(_world.War is null);
    }

    private string RegionOf(SystemId system) => _maps.Data.Find(system) is { } known ? _maps.Data[known.Region].Name.In(_maps.Language) : "";

    private string Missing(bool isUnknown) => !_world.HasInternet ? Strings.LensNoInternet : isUnknown ? Strings.LensWaiting : Strings.NothingNow;

    private Row Make(Incursion incursion)
    {
        var constellation = _maps.Data.Find(incursion.Constellation);
        string name = constellation is null ? _maps.Name(incursion.Staging) : $"{constellation.Name.In(_maps.Language)}, {_maps.Data[constellation.Region].Name.In(_maps.Language)}";
        return new Row(
            name, string.Join(" · ", new[]
            {
                WorldText.Of(incursion.State), Strings.Format(Strings.IncursionInfluence, WorldText.Percent(incursion.Influence)), Strings.Format(Strings.IncursionStaging, _maps.Name(incursion.Staging)),
                incursion.HasBoss ? Strings.IncursionBoss : null,
            }.OfType<string>()),
            LensColours.Incursion, new RelayCommand(() => _navigation.ShowConstellation(incursion.Constellation)), Progress: incursion.Influence);
    }

    private Row Make(Insurgency insurgency) => new(
        $"{_maps.Name(insurgency.Pirates)} · {_maps.Name(insurgency.Origin)}",
        $"{Strings.Format(Strings.InsurgencyCorruption, insurgency.Systems.Count(system => system.CorruptionStage >= LastStage), insurgency.CorruptionGoal)}\n{Strings.Format(Strings.InsurgencySuppression, insurgency.Systems.Count(system => system.SuppressionStage >= LastStage), insurgency.SuppressionGoal)}",
        LensColours.Of(LensKind.Insurgency, 1), new RelayCommand(() => _navigation.ShowSystem(insurgency.Origin)));

    private void Show(WarSystem system) => _navigation.ShowSystem(system.System);
}
