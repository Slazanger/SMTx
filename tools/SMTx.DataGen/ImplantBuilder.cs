using SMTx.Core.Characters;
using SMTx.Core.Maps;

namespace SMTx.DataGen;

/// <summary>Picks the implants out of CCP's list of all types: everything that goes into an implant slot.</summary>
internal static class ImplantBuilder
{
    private const int ImplantCategory = 20, SlotAttribute = 331;

    public static ImplantData Build(Export export)
    {
        var groups = export.Groups.Where(group => group.Category == ImplantCategory).Select(group => group.Id).ToHashSet();
        var slots = export.Dogma.SelectMany(type => (type.Attributes ?? []).Where(attribute => attribute.Id == SlotAttribute).Select(attribute => (type.Type, Slot: (int)attribute.Value)))
            .ToDictionary(type => type.Type, type => type.Slot);

        // Implants that are no longer published can still be in use. Boosters are in the same category, but have no such slot.
        var implants = export.Types.Where(type => groups.Contains(type.Group) && slots.ContainsKey(type.Id))
            .Select(type => new Implant(new(type.Id), ShipBuilder.Name(type.Name), slots[type.Id])).ToList();
        return implants.Count > 0
            ? new ImplantData(new MapDataSource(export.Release, export.Build), implants)
            : throw new DataGenException($"The export has no implants in category {ImplantCategory} with attribute {SlotAttribute}. CCP may have changed its numbers.");
    }
}
