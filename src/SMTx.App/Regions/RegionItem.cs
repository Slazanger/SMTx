using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Details;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Regions;

/// <summary>A region in the overview.</summary>
/// <param name="empire">The colour of the empire it belongs to. Null for others.</param>
public sealed partial class RegionItem(RegionBox box, string name, string? faction, SKColor? empire) : ObservableObject
{
    public RegionId Id => box.Region;

    /// <summary>The middle, which is all that the look of the box may not change.</summary>
    public double CentreX => box.X + (RegionsLayout.BoxWidth / 2);

    public double CentreY => box.Y + (RegionsLayout.BoxHeight / 2);

    public string Name => name;

    public string? Faction => faction;

    /// <summary>What the active character thinks of those who hold it, on average. Null if they are strangers, or nobody is signed in.</summary>
    [ObservableProperty]
    public partial double? Standing { get; set; }

    /// <summary>What the subject on show says. Null if it says nothing about this region.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(Mark), nameof(Value), nameof(Edge), nameof(Empire), nameof(Share))]
    public partial RegionReading? Reading { get; set; }

    /// <summary>Without anything to say, the box names the faction. Only where that cannot be mistaken for the subject.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(Empire))]
    public partial bool NamesFaction { get; set; } = true;

    /// <summary>The line under the name.</summary>
    public string? Detail => Reading is { } reading ? reading.Text : NamesFaction ? faction : null;

    /// <summary>The standing towards the alliance in it. Null without one.</summary>
    public NameMark? Mark => Reading?.Mark;

    public string? Value => Reading?.Value;

    /// <summary>The colour of the subject on show. The line under the name says the same.</summary>
    public SKColor? Edge => Reading?.Edge;

    /// <summary>How long the bar is that compares a count with the largest one, from 0 to 1. Null for no bar.</summary>
    public double? Share => Reading?.Share;

    /// <summary>A small mark beside the name of an empire. Not at the edge, where it would look like a standing.</summary>
    public SKColor? Empire => Reading is null && NamesFaction ? empire : null;

    /// <summary>A gate joins it to the region under the pointer.</summary>
    [ObservableProperty]
    public partial bool IsLinked { get; set; }

    /// <summary>The selected system is in it.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>It is around the selected region, as far as the focus reaches.</summary>
    [ObservableProperty]
    public partial bool IsNear { get; set; }

    /// <summary>It has nothing to do with the selected region.</summary>
    [ObservableProperty]
    public partial bool IsDim { get; set; }
}

public sealed partial class RegionLink(RegionItem a, RegionItem b) : ObservableObject
{
    public RegionItem A => a;

    public RegionItem B => b;

    /// <summary>It leads to the region under the pointer.</summary>
    [ObservableProperty]
    public partial bool IsLinked { get; set; }

    /// <summary>It leads to the selected region.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>It is on the way from the selected region to one that the focus reaches.</summary>
    [ObservableProperty]
    public partial bool IsNear { get; set; }

    [ObservableProperty]
    public partial bool IsDim { get; set; }

    /// <summary>The active character's route goes through this border.</summary>
    [ObservableProperty]
    public partial bool IsRoute { get; set; }
}

/// <summary>A region at a glance: under the pointer, or selected.</summary>
/// <param name="Time">Which hour the numbers are about. Null if there are none.</param>
public sealed record RegionCard(RegionItem Region, IReadOnlyList<Fact> Facts, string? Time);
