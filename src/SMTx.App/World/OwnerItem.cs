using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The facts about an owner of systems in a region.</summary>
/// <param name="Id">The ID of the alliance or faction.</param>
/// <param name="Ticker">Null for factions, and while it is unknown.</param>
/// <param name="Count">The number of systems they hold.</param>
/// <param name="Share">Their share of all systems in the region, from 0 to 1.</param>
/// <param name="Standing">The active character's standing towards them. Null if they are not a contact.</param>
/// <param name="Level">The standing as a level. Null for factions, and while no standings are known at all.</param>
/// <param name="Others">The characters who disagree. Null if nobody does.</param>
/// <param name="Mark">The name with its ticker, for colouring by standing. Null without a standing.</param>
public sealed record OwnerFacts(long Id, string Name, string? Ticker, int Count, double Share, double? Standing, StandingLevel? Level, string? Others, NameMark? Mark = null);

/// <summary>
/// One owner in a list, with the actions available to the player. The item is kept when its logo arrives and changes its colour,
/// so that the list does not have to be rebuilt.
/// </summary>
public sealed partial class OwnerItem(OwnerFacts facts, SystemId system) : ObservableObject
{
    public OwnerFacts Facts { get; } = facts;

    /// <summary>Their capital, or otherwise one of their systems.</summary>
    public SystemId System { get; } = system;

    /// <summary>The owner's colour in the map background.</summary>
    [ObservableProperty]
    public partial SKColor Colour { get; set; }

    /// <summary>An image file. Null while there is none.</summary>
    [ObservableProperty]
    public partial byte[]? Logo { get; set; }

    /// <summary>Shows <see cref="System"/>.</summary>
    public required ICommand Show { get; init; }

    /// <summary>Highlights their systems on the map, or turns the highlight off.</summary>
    public required ICommand Highlight { get; init; }

    /// <summary>Shows only their systems on the map.</summary>
    public required ICommand Pick { get; init; }

    /// <summary>Opens their zKillboard page. Null for factions.</summary>
    public required ICommand? Open { get; init; }

    public string Name => NameOf(Facts.Ticker, Facts.Name);

    /// <summary>The name, coloured by standing.</summary>
    public NameMark? Mark => Facts.Mark;

    public string Percent => WorldText.Percent(Facts.Share);

    public string Systems => Strings.Format(Strings.SystemCount, Facts.Count);

    /// <summary>Null if there is nothing to say.</summary>
    public string? Standing => Facts.Level is { } level ? WorldText.Of(level) : null;

    /// <summary>Whether there is a colour for the standing, as on the map. An owner who is not a contact has none there either.</summary>
    public bool HasStandingColour => Facts is { Standing: not null, Level: not null };

    public SKColor StandingColour => HasStandingColour ? ValueColours.OfStanding(Facts.Level!.Value - StandingLevel.Neutral) : SKColors.Transparent;

    public static string NameOf(string? ticker, string name) => ticker is null ? name : $"[{ticker}] {name}";

    public bool HasOpen => Open is not null;

    /// <summary>Everything as text.</summary>
    public string Summary => string.Join('\n', new[] { Name, $"{Systems} ({Percent})", Standing is { } standing ? $"{Strings.BackgroundStandings}: {standing}" : null, Facts.Others }.OfType<string>());
}
