using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Universe;

namespace SMTx.App.World;

/// <summary>Conflicts of every kind around the active character.</summary>
public sealed partial class ConflictsNearby : ObservableObject
{
    private readonly IReadOnlyList<ConflictPart> _kinds;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly SettingsService _settings;
    private SystemId? _place;

    public ConflictsNearby(IReadOnlyList<ConflictPart> kinds, LiveData live, WorldData world, MapWorkspace maps, SettingsService settings)
    {
        (_kinds, _live, _world, _maps, _settings) = (kinds, live, world, maps, settings);
        Areas =
        [
            new(NearbyArea.All, Strings.NearbyAll), new(NearbyArea.Region, Strings.NearbyRegion),
            new(NearbyArea.FiveJumps, Strings.Format(Strings.WithinJumps, 5)), new(NearbyArea.TenJumps, Strings.Format(Strings.WithinJumps, 10)),
        ];
    }

    /// <summary>The conflicts, nearest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ConflictItem> Items { get; private set; } = [];

    [ObservableProperty]
    public partial string? None { get; private set; }

    /// <summary>The active character's location is known, so there is something to filter by.</summary>
    [ObservableProperty]
    public partial bool HasPlace { get; private set; }

    public IReadOnlyList<Choice<NearbyArea>> Areas { get; }

    public Choice<NearbyArea> Area
    {
        get => Areas.FirstOrDefault(choice => choice.Value == Saved.Nearby) ?? Areas[0];
        set
        {
            if (value is not null && value.Value != Saved.Nearby)
            {
                _settings.Change(s => s with { Conflicts = Saved with { Nearby = value.Value } });
                OnPropertyChanged();
                Filter();
            }
        }
    }

    /// <summary>The active character has moved or been switched since the distances were calculated.</summary>
    public bool IsOutdated => _live.ActiveCharacter?.System != _place;

    private ConflictSettings Saved => _settings.Current.Conflicts;

    public void Refresh()
    {
        _place = _live.ActiveCharacter?.System;
        HasPlace = _place is not null;
        foreach (var item in _kinds.SelectMany(kind => kind.All))
        {
            item.Update(system => _live.JumpsBetween(_place, system));
        }

        Filter();
    }

    private void Filter()
    {
        var region = _place is { } place ? _maps.Data.Find(place)?.Region : null;
        var all = _kinds.SelectMany(kind => kind.All).ToList();
        var near = !HasPlace ? all : all.Where(item => Area.Value switch
        {
            NearbyArea.Region => region is not null && item.Systems.Any(system => _maps.Data.Find(system)?.Region == region),
            NearbyArea.FiveJumps => item.Jumps <= 5,
            NearbyArea.TenJumps => item.Jumps <= 10,
            _ => true,
        });

        // The sort is stable, so conflicts at the same distance keep their order.
        Items = Lists.Keep(Items, [.. near.OrderBy(item => item.Jumps ?? int.MaxValue)]);
        None = Items.Count > 0 ? null : all.Count > 0 ? Strings.NearbyNone : ConflictPart.WhyNone(_world, _kinds.All(kind => kind.IsUnknown));
    }
}
