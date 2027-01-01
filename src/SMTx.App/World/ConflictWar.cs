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

/// <summary>How faction warfare stands: the four militias, and the systems they fight for.</summary>
public sealed partial class ConflictWar : ConflictPart
{
    private readonly SettingsService _settings;
    private IReadOnlyList<ContestedItem> _contested = [];

    // The filter lasts until the app ends.
    private FactionId? _onlyFaction;

    public ConflictWar(WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings)
        : base(ConflictTab.War, WorldParts.War, world, maps, navigation)
    {
        _settings = settings;
        Orders =
        [
            new(ContestedOrder.MostContested, Strings.SortMostContested), new(ContestedOrder.LeastContested, Strings.SortLeastContested),
            new(ContestedOrder.System, Strings.SortSystem), new(ContestedOrder.Faction, Strings.SortFaction),
        ];
        MakeFactionChoices();
    }

    /// <summary>How the four militias stand, those with the most systems first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MilitiaItem> Militias { get; private set; } = [];

    [ObservableProperty]
    public partial string? None { get; private set; }

    /// <summary>The systems that somebody fights for, as far as the filter lets them through and in the chosen order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ContestedItem> Contested { get; private set; } = [];

    /// <summary>Why no system is listed although there is a war. Null if some are.</summary>
    [ObservableProperty]
    public partial string? NoContested { get; private set; }

    public IReadOnlyList<Choice<ContestedOrder>> Orders { get; }

    public Choice<ContestedOrder> Order
    {
        get => Orders.FirstOrDefault(choice => choice.Value == Saved.Contested) ?? Orders[0];
        set
        {
            if (value is not null && value.Value != Saved.Contested)
            {
                _settings.Change(s => s with { Conflicts = Saved with { Contested = value.Value } });
                OnPropertyChanged();
                FilterContested();
            }
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<Choice<FactionId?>> Factions { get; private set; } = [];

    public Choice<FactionId?> Faction
    {
        get => Factions.FirstOrDefault(choice => choice.Value == _onlyFaction) ?? Factions[0];
        set
        {
            if (value is not null && value.Value != _onlyFaction)
            {
                _onlyFaction = value.Value;
                OnPropertyChanged();
                FilterContested();
            }
        }
    }

    public override IReadOnlyList<ConflictItem> All => _contested;

    public override bool IsUnknown => World.War is null;

    private ConflictSettings Saved => _settings.Current.Conflicts;

    public override void OnNamesChanged() => FindLogos();

    public override void Refresh()
    {
        var war = World.War?.Systems.Values ?? [];
        var facts = war.GroupBy(system => system.Occupier).OrderByDescending(side => side.Count()).ThenBy(side => side.Key.Value).Select(side => new MilitiaFacts(
            side.Key, Maps.Name(side.Key), side.Count(), side.Count(system => system.Position == WarPosition.Frontline), side.Count(system => system.Owner != system.Occupier),
            side.OrderByDescending(system => system.Progress).ThenBy(system => system.System.Value).First().System)).ToList();
        if (!facts.SequenceEqual(Militias.Select(militia => militia.Facts)))
        {
            Militias = [.. facts.Select(militia => new MilitiaItem(militia, new RelayCommand(() => Navigation.ShowSystem(militia.Hardest))))];
        }

        _contested = KeepItems(_contested, war.Where(system => system.Points > 0).OrderByDescending(system => system.Progress).ThenBy(system => system.System.Value).Select(Make));
        FindLogos();
        None = Militias.Count > 0 ? null : Missing;
        MakeFactionChoices();
        FilterContested();
    }

    /// <summary>They are asked for as soon as the factions are known, so that changing the tab asks for nothing.</summary>
    private void FindLogos()
    {
        foreach (var militia in Militias)
        {
            militia.Logo = World.LogoOf(militia.Facts.Faction);
        }
    }

    public override ConflictSummary Summarise()
    {
        var war = World.War?.Systems.Values ?? [];
        return Summarise(Strings.LensWar, Icons.Conflicts, "conflict-war", Militias.Count, None,
            Counts([(Strings.WarFrontline, war.Count(system => system.Position == WarPosition.Frontline)), (Strings.ColumnContested, _contested.Count)]));
    }

    public override MapLook Highlight(MapLook look) => look with { Lens = LensKind.War };

    public override MapLook EndHighlight(MapLook look, MapLook before) => look with { Lens = before.Lens };

    private void MakeFactionChoices()
    {
        var factions = Lists.Keep(Factions,
        [
            new(null, Strings.AnyFaction),
            .. Militias.Select(militia => (FactionId?)militia.Facts.Faction).Append(_onlyFaction).OfType<FactionId>().Distinct()
                .Select(faction => new Choice<FactionId?>(faction, Maps.Name(faction))).OrderBy(choice => choice.Name, Lists.ByText),
        ]);
        if (factions != Factions)
        {
            Factions = factions;
            OnPropertyChanged(nameof(Faction));
        }
    }

    private void FilterContested()
    {
        // They come with the most contested first, and sorting keeps the order of those that are equal.
        var shown = _contested.Where(system => _onlyFaction is null || system.War.Occupier == _onlyFaction);
        Contested = Lists.Keep(Contested, [.. Order.Value switch
        {
            ContestedOrder.LeastContested => shown.OrderBy(system => system.Progress),
            ContestedOrder.System => shown.OrderBy(system => system.Name, Lists.ByText),
            ContestedOrder.Faction => shown.OrderBy(system => system.Faction, Lists.ByText),
            _ => shown,
        }]);
        NoContested = Contested.Count > 0 || None is not null ? null : _contested.Count > 0 ? Strings.ConflictsAllHidden : Strings.NothingContested;
    }

    private ContestedItem Make(WarSystem system) => new(system, Maps.Name(system.Occupier))
    {
        Name = Maps.Name(system.System),
        Region = RegionOf(system.System),
        Show = new RelayCommand(() => Navigation.ShowSystem(system.System)),
        ShowRegion = ShowRegionOf(system.System),
    };
}
