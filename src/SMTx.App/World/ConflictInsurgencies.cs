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

/// <summary>Where pirates are trying to take systems in faction warfare.</summary>
public sealed partial class ConflictInsurgencies(WorldData world, MapWorkspace maps, Navigation navigation) : ConflictPart(ConflictTab.Insurgencies, WorldParts.Insurgencies, world, maps, navigation)
{
    private const int LastStage = 5;

    [ObservableProperty]
    public partial IReadOnlyList<InsurgencyItem> Items { get; private set; } = [];

    /// <summary>Why there are no insurgencies. Null if there are any.</summary>
    [ObservableProperty]
    public partial string? None { get; private set; }

    public override IReadOnlyList<ConflictItem> All => Items;

    public override bool IsUnknown => World.Insurgencies is null;

    public override void Refresh()
    {
        Items = KeepItems(Items, (World.Insurgencies?.Insurgencies ?? []).Select(Make));
        None = Items.Count > 0 ? null : World.IsWebPage ? Strings.InsurgenciesNotInBrowser : Missing;
    }

    public override ConflictSummary Summarise() => Summarise(Strings.TabInsurgencies, Icons.Insurgency, "conflict-insurgency", Items.Count, None,
        string.Join(" · ", Items.Select(insurgency => insurgency.Name).Distinct()));

    public override MapLook Highlight(MapLook look) => look with { Value = ValueKind.Insurgency };

    public override MapLook EndHighlight(MapLook look, MapLook before) => look with { Value = before.Value };

    private InsurgencyItem Make(Insurgency insurgency) => new(
        insurgency, Maps.Name(insurgency.Origin), new(insurgency.Systems.Count(system => system.CorruptionStage >= LastStage), insurgency.CorruptionGoal),
        new(insurgency.Systems.Count(system => system.SuppressionStage >= LastStage), insurgency.SuppressionGoal))
    {
        Name = Maps.Name(insurgency.Pirates),
        Region = RegionOf(insurgency.Origin),
        Show = new RelayCommand(() => Navigation.ShowSystem(insurgency.Origin)),
        ShowRegion = ShowRegionOf(insurgency.Origin),
    };
}
