using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Sansha incursions, by constellation.</summary>
public sealed partial class ConflictIncursions(WorldData world, MapWorkspace maps, Navigation navigation) : ConflictPart(ConflictTab.Incursions, WorldParts.Incursions, world, maps, navigation)
{
    /// <summary>The incursions, highest influence first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<IncursionItem> Items { get; private set; } = [];

    /// <summary>Why there are no incursions. Null if there are any.</summary>
    [ObservableProperty]
    public partial string? None { get; private set; }

    public override IReadOnlyList<ConflictItem> All => Items;

    public override bool IsUnknown => World.Incursions is null;

    public override void Refresh()
    {
        Items = KeepItems(Items, (World.Incursions?.Incursions ?? []).OrderByDescending(incursion => incursion.Influence).Select(Make));
        None = Items.Count > 0 ? null : Missing;
    }

    public override ConflictSummary Summarise() => Summarise(Strings.TabIncursions, Icons.Incursion, "conflict-incursion", Items.Count, None,
        Counts((World.Incursions?.Incursions ?? []).CountBy(incursion => incursion.State).OrderBy(state => state.Key).Select(state => (WorldText.Of(state.Key), state.Value))));

    public override MapLook Highlight(MapLook look) => look with { Background = BackgroundKind.Incursions };

    public override MapLook EndHighlight(MapLook look, MapLook before) => look with { Background = before.Background };

    private IncursionItem Make(Incursion incursion)
    {
        var constellation = Maps.Data.Find(incursion.Constellation);
        string staging = Maps.Name(incursion.Staging);
        return new(incursion, staging)
        {
            Name = constellation?.Name.In(Maps.Language) ?? staging,
            Region = constellation is null ? RegionOf(incursion.Staging) : Maps.Data[constellation.Region].Name.In(Maps.Language),
            Show = new RelayCommand(() => Navigation.ShowConstellation(incursion.Constellation)),
            ShowStaging = new RelayCommand(() => Navigation.ShowSystem(incursion.Staging)),
            ShowRegion = ShowRegionOf(incursion.Staging),
        };
    }
}
