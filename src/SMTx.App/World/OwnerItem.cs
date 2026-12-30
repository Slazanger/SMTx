using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>What is known about somebody who holds systems of a region.</summary>
/// <param name="Id">The alliance or faction.</param>
/// <param name="Ticker">Null for factions, and while it is not known.</param>
/// <param name="Count">How many systems they hold.</param>
/// <param name="Share">The part of all systems of the region, from 0 to 1.</param>
/// <param name="Standing">What the active character thinks of them. Null for no contact.</param>
/// <param name="Level">The same in steps. Null for factions, and while no standings are known at all.</param>
/// <param name="Others">Who disagrees. Null if nobody does.</param>
/// <param name="Mark">The name with its ticker, for the colour of the standing. Null without one.</param>
public sealed record OwnerFacts(long Id, string Name, string? Ticker, int Count, double Share, double? Standing, StandingLevel? Level, string? Others, NameMark? Mark = null);

/// <summary>One owner in a list, with what a player can do. It stays the same when its logo arrives, and its colour with it, so that the list does not have to be made again.</summary>
public sealed partial class OwnerItem(OwnerFacts facts, SystemId system) : ObservableObject
{
    public OwnerFacts Facts { get; } = facts;

    /// <summary>Their capital, or else one of their systems.</summary>
    public SystemId System { get; } = system;

    /// <summary>The one that the ground of the map has.</summary>
    [ObservableProperty]
    public partial SKColor Colour { get; set; }

    /// <summary>An image file, or null while there is none.</summary>
    [ObservableProperty]
    public partial byte[]? Logo { get; set; }

    /// <summary>Shows <see cref="System"/>.</summary>
    public required ICommand Show { get; init; }

    /// <summary>Lets their systems stand out between those of others on the map, or no longer.</summary>
    public required ICommand Highlight { get; init; }

    /// <summary>Leaves only them on the map.</summary>
    public required ICommand Pick { get; init; }

    /// <summary>Their page at zKillboard. Null for factions.</summary>
    public required ICommand? Open { get; init; }

    public string Name => NameOf(Facts.Ticker, Facts.Name);

    /// <summary>The name in the colour of the standing.</summary>
    public NameMark? Mark => Facts.Mark;

    public string Percent => WorldText.Percent(Facts.Share);

    public string Systems => Strings.Format(Strings.SystemCount, Facts.Count);

    /// <summary>Null if there is nothing to say.</summary>
    public string? Standing => Facts.Level is { } level ? WorldText.Of(level) : null;

    /// <summary>The colour on the map. Somebody who is no contact has none there either.</summary>
    public bool HasStandingColour => Facts is { Standing: not null, Level: not null };

    public SKColor StandingColour => HasStandingColour ? LensColours.OfStanding(Facts.Level!.Value - StandingLevel.Neutral) : SKColors.Transparent;

    public static string NameOf(string? ticker, string name) => ticker is null ? name : $"[{ticker}] {name}";

    public bool HasOpen => Open is not null;

    /// <summary>Everything in words.</summary>
    public string Summary => string.Join('\n', new[] { Name, $"{Systems} ({Percent})", Standing is { } standing ? $"{Strings.GroundStandings}: {standing}" : null, Facts.Others }.OfType<string>());
}
