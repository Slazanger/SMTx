using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Characters;

namespace SMTx.App.Travel;

/// <summary>The characters chosen by the player to receive the same destination. The choice lasts until the app closes, and outlives the shell. Nobody is chosen automatically.</summary>
public sealed class Recipients
{
    private ImmutableHashSet<string> _picked = [];

    /// <summary>The chosen characters changed, or the list was opened or closed.</summary>
    public event Action? Changed;

    /// <summary>The player has the list open.</summary>
    public bool IsOpen
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Changed?.Invoke();
            }
        }
    }

    public bool Has(string character) => _picked.Contains(character);

    public void Pick(string character, bool isPicked)
    {
        var picked = isPicked ? _picked.Add(character) : _picked.Remove(character);
        if (picked != _picked)
        {
            _picked = picked;
            Changed?.Invoke();
        }
    }
}

/// <summary>A character that can receive a destination, their current route, and whether it is set in the game.</summary>
public sealed class RecipientItem(Character character, TravelService travel, MapWorkspace maps) : ObservableObject
{
    private Character _now = character;

    public string Name => _now.Name;

    public string Place => _now.PlaceIn(maps);

    public bool IsPicked
    {
        get => travel.Recipients.Has(Name);
        set => travel.Recipients.Pick(Name, value);
    }

    /// <summary>The character's destination and how far away it is. Null if there is none.</summary>
    public string? Destination { get; private set; }

    /// <summary>The status of the route in the game, or why it cannot be set there. Null if there is nothing to report.</summary>
    public string? Game { get; private set; }

    public void Update(Character character)
    {
        _now = character;
        Destination = DescribeDestination();
        Game = travel.Game.NewsOf(Name) ?? (travel.Game.ObstacleFor(Name) is { } reason ? Strings.Format(Strings.RouteOnlyInApp, reason) : null);
        OnPropertyChanged(string.Empty);
    }

    private string? DescribeDestination()
    {
        if (travel.Routes.StopsOf(Name) is not [.., var last])
        {
            return null;
        }

        var route = travel.RouteOf(Name);
        return route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, maps.Name(stop))
            : Strings.Format(Strings.RouteTo, maps.Name(last)) + (route.Jumps > 0 ? $" · {Strings.Format(Strings.JumpsCount, route.Jumps)}" : "");
    }
}

/// <summary>Sends a destination to the chosen characters, and shows the result for each.</summary>
public sealed partial class RecipientsViewModel : ObservableObject, IDisposable
{
    private readonly TravelService _travel;
    private readonly LiveData _live;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;

    public RecipientsViewModel(TravelService travel, LiveData live, MapWorkspace maps, Navigation navigation)
    {
        (_travel, _live, _maps, _navigation) = (travel, live, maps, navigation);
        travel.Recipients.Changed += Refresh;
        travel.Routes.Changed += Refresh;
        travel.Game.Changed += Refresh;
        live.CharactersChanged += Refresh;
        navigation.SelectionChanged += Refresh;
        Refresh();
    }

    public ImmutableArray<RecipientItem> Items { get; private set; } = [];

    /// <summary>With only one character there is nothing to choose.</summary>
    public bool HasSeveral => _live.Characters.Length > 1;

    public bool IsOpen
    {
        get => _travel.Recipients.IsOpen;
        set => _travel.Recipients.IsOpen = value;
    }

    public string DestinationText => $"{Strings.SetDestination}: {SystemName}";

    public string WaypointText => $"{Strings.AddWaypoint}: {SystemName}";

    public bool HasSystem => _navigation.Selected is not null;

    private string SystemName => _navigation.Selected is { } system ? _maps.Name(system) : "";

    /// <summary>Only characters that still exist.</summary>
    private ImmutableArray<string> Picked => [.. _live.Characters.Select(character => character.Name).Where(_travel.Recipients.Has)];

    private bool HasPicked => !Picked.IsEmpty;

    private bool CanSend => HasSystem && HasPicked;

    public void Dispose()
    {
        _travel.Recipients.Changed -= Refresh;
        _travel.Routes.Changed -= Refresh;
        _travel.Game.Changed -= Refresh;
        _live.CharactersChanged -= Refresh;
        _navigation.SelectionChanged -= Refresh;
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private void SetDestination() => _travel.Routes.SetDestination(_navigation.Selected!.Value, Picked);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private void AddWaypoint() => _travel.Routes.AddStop(_navigation.Selected!.Value, Picked);

    [RelayCommand(CanExecute = nameof(HasPicked))]
    private void Clear() => _travel.Routes.Clear(Picked);

    private void Refresh()
    {
        // Existing items are kept, so that keyboard focus is not lost.
        var characters = _live.Characters;
        if (!Items.Select(item => item.Name).SequenceEqual(characters.Select(character => character.Name)))
        {
            Items = [.. characters.Select(character => Items.FirstOrDefault(item => item.Name == character.Name) ?? new RecipientItem(character, _travel, _maps))];
        }

        // Finding everybody's route takes a while, so only do it while the list is open.
        if (IsOpen)
        {
            foreach (var (item, character) in Items.Zip(characters))
            {
                item.Update(character);
            }
        }

        OnPropertyChanged(string.Empty);
        SetDestinationCommand.NotifyCanExecuteChanged();
        AddWaypointCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }
}
