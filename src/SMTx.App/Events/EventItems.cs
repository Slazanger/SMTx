using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Intel;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Events;

/// <summary>What a row of a list is about: an event, or a system with its events.</summary>
public interface IEventRow
{
    /// <summary>Where it is on the map. Null if nobody knows.</summary>
    SystemId? System { get; }

    /// <summary>All of it as a text, for what does not fit and for screen readers.</summary>
    string Summary { get; }

    /// <summary>What the active character thinks of who it is about, as a colour. Transparent if there is nothing to say.</summary>
    SKColor StandingColour { get; }

    /// <summary>Brings the map there.</summary>
    IRelayCommand Show { get; }
}

/// <summary>One event: a report or a kill.</summary>
/// <param name="Place">The systems it is about, in the player's language.</param>
/// <param name="Distance">How far that is from the nearest character, and who that is.</param>
/// <param name="Jumps">Only how far.</param>
/// <param name="State">What kind of event it is, in words, because colour alone is not enough.</param>
/// <param name="Lines">The messages, taken apart.</param>
/// <param name="Brief">The same without what a row in columns shows elsewhere.</param>
/// <param name="Worth">What was lost, in ISK. Null for reports.</param>
public sealed record EventItem(
    long Id, DateTimeOffset When, string Time, string Channel, string Sender, string? Place, SystemId? System, string? Distance, string? Jumps, EventKind Kind, string State, bool IsOld,
    ImmutableArray<ImmutableArray<IntelWord>> Lines, ImmutableArray<ImmutableArray<IntelWord>> Brief, string? Worth, IRelayCommand Show, IAsyncRelayCommand? OpenLink) : IEventRow
{
    /// <summary>What the active character thinks of who lost the ship, as a colour. The sender says it in words. Null if there is nothing to say.</summary>
    public SKColor? Standing { get; init; }

    /// <summary>The same for the alliance that <see cref="Sender"/> names.</summary>
    public NameMark? SenderMark { get; init; }

    /// <summary>The ticker of the alliance that lost the ship. Null for reports, without an alliance, and while it is not known.</summary>
    public string? Ticker { get; init; }

    /// <summary>What the active character thinks of that alliance, for the colour of <see cref="Ticker"/>.</summary>
    public NameMark? TickerMark { get; init; }

    /// <summary>The icon that what was lost has in the game's overview. Null for reports, and for what the app does not know.</summary>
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

    // The list looks for rows all the time. The view model keeps each while nothing about it changes, so the same row is the same object.
    public bool Equals(EventItem? other) => ReferenceEquals(this, other);

    public override int GetHashCode() => Id.GetHashCode();
}

/// <param name="Name">What it is, and how many there are.</param>
public sealed record KindCount(EventKind Kind, string Name);

/// <summary>The events in one system. It stays the same object when events come and go, so that it stays open.</summary>
public sealed partial class EventGroup(SystemId? system, string name, IRelayCommand show) : ObservableObject, IEventRow
{
    public SystemId? System { get; } = system;

    public string Name { get; } = name;

    /// <summary>None: the events in it can be about anybody.</summary>
    public SKColor StandingColour => SKColors.Transparent;

    public IRelayCommand Show { get; } = show;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial int Count { get; set; }

    /// <summary>When the newest event was.</summary>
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
