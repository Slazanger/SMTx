using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Intel;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Events;

/// <summary>The subject of a list row: an event, or a system with its events.</summary>
public interface IEventRow
{
    /// <summary>The system on the map. Null if it is unknown.</summary>
    SystemId? System { get; }

    /// <summary>The whole row as text, for screen readers and for anything that does not fit.</summary>
    string Summary { get; }

    /// <summary>The active character's standing towards whoever the row is about, as a colour. Transparent if there is nothing to show.</summary>
    SKColor StandingColour { get; }

    /// <summary>Moves the map there.</summary>
    IRelayCommand Show { get; }
}

/// <summary>One event: a report or a kill.</summary>
/// <param name="Place">The systems it is about, in the player's language.</param>
/// <param name="Distance">The distance to the nearest character, and who that is.</param>
/// <param name="Jumps">Only the distance.</param>
/// <param name="State">The kind of event in words, because colour alone is not enough.</param>
/// <param name="Lines">The messages, split into their parts.</param>
/// <param name="Brief">The same, without the parts that a row in columns shows elsewhere.</param>
/// <param name="Worth">The value of the loss, in ISK. Null for reports.</param>
public sealed record EventItem(
    long Id, DateTimeOffset When, string Time, string Channel, string Sender, string? Place, SystemId? System, string? Distance, string? Jumps, EventKind Kind, string State, bool IsOld,
    ImmutableArray<ImmutableArray<IntelWord>> Lines, ImmutableArray<ImmutableArray<IntelWord>> Brief, string? Worth, IRelayCommand Show, IAsyncRelayCommand? OpenLink) : IEventRow
{
    /// <summary>The active character's standing towards whoever lost the ship, as a colour. The sender gives it in words. Null if there is nothing to show.</summary>
    public SKColor? Standing { get; init; }

    /// <summary>The same, for the alliance named in <see cref="Sender"/>.</summary>
    public NameMark? SenderMark { get; init; }

    /// <summary>The ticker of the alliance that lost the ship. Null for reports, if there is no alliance, and while it is unknown.</summary>
    public string? Ticker { get; init; }

    /// <summary>The active character's standing towards that alliance, for the colour of <see cref="Ticker"/>.</summary>
    public NameMark? TickerMark { get; init; }

    /// <summary>The lost ship or structure's icon in the game's overview. Null for reports, and for types that the app does not know.</summary>
    public string? Overview { get; init; }

    public bool HasStanding => Standing is not null;

    public SKColor StandingColour => Standing ?? SKColors.Transparent;

    public string Source => string.Join(" · ", new[] { Sender, Channel }.Where(text => text.Length > 0));

    public bool HasLink => OpenLink is not null;

    public bool IsKill => Kind is EventKind.ShipLost or EventKind.PodLost;

    public string Summary => string.Join('\n',
    [
        string.Join(" · ", new[] { Time, Place, State, Distance }.OfType<string>()),
        .. Lines.Select(line => string.Concat(line.Select(word => word.Text))),
        Source,
    ]).TrimEnd();

    // The list looks up rows constantly. The view model keeps each row while nothing about it changes, so the same row is always the same object.
    public bool Equals(EventItem? other) => ReferenceEquals(this, other);

    public override int GetHashCode() => Id.GetHashCode();
}

/// <param name="Name">The kind of event, and how many there are.</param>
public sealed record KindCount(EventKind Kind, string Name);

/// <summary>The events in one system. It remains the same object as events come and go, so that it stays open.</summary>
public sealed partial class EventGroup(SystemId? system, string name, IRelayCommand show) : ObservableObject, IEventRow
{
    public SystemId? System { get; } = system;

    public string Name { get; } = name;

    /// <summary>None: the events in the group can be about anybody.</summary>
    public SKColor StandingColour => SKColors.Transparent;

    public IRelayCommand Show { get; } = show;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial int Count { get; set; }

    /// <summary>The time of the newest event.</summary>
    [ObservableProperty]
    public partial string Time { get; set; } = "";

    [ObservableProperty]
    public partial string? Jumps { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    public ImmutableArray<KindCount> Kinds
    {
        get;
        set
        {
            if (!field.SequenceEqual(value))
            {
                field = value;
                OnPropertyChanged();
            }
        }
    } = [];
}
