using System.Collections.Immutable;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>One conflict in a list. The same item is kept as time passes and the character moves, so that the list does not have to be rebuilt.</summary>
/// <param name="key">Everything that the item says. Two items with the same key are the same.</param>
/// <param name="system">The system that a click selects.</param>
/// <param name="systems">All systems involved. The distance is measured to the nearest one.</param>
public abstract partial class ConflictItem(object key, SystemId system, ImmutableArray<SystemId> systems) : ObservableObject
{
    public object Key { get; } = key;

    public SystemId System { get; } = system;

    public ImmutableArray<SystemId> Systems { get; } = systems;

    /// <summary>The name of a system, a constellation or an owner.</summary>
    public required string Name { get; init; }

    /// <summary>Empty if unknown.</summary>
    public required string Region { get; init; }

    /// <summary>Shows the conflict on the map.</summary>
    public required ICommand Show { get; init; }

    public required ICommand ShowRegion { get; init; }

    /// <summary>The kind of conflict.</summary>
    public abstract string Category { get; }

    public abstract string Icon { get; }

    /// <summary>A style class that the theme has a colour for.</summary>
    public abstract string Look { get; }

    /// <summary>The current state, in a few words.</summary>
    public abstract string Status { get; }

    /// <summary>The distance from the active character. Null while their location is unknown, and if there is no route by stargate.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Distance), nameof(Summary))]
    public partial int? Jumps { get; private set; }

    public string? Distance => Jumps is { } jumps ? Strings.Format(Strings.JumpsShort, jumps) : null;

    /// <summary>Everything as text.</summary>
    public string Summary => string.Join('\n', new[] { Heading, Facts, Jumps is { } jumps ? Strings.Format(Strings.JumpsCount, jumps) : null }.OfType<string>());

    protected abstract string Facts { get; }

    protected virtual string Heading => Region.Length > 0 ? $"{Name} · {Region}" : Name;

    public void Update(Func<SystemId, int?> jumpsTo) => Jumps = Systems.Min(jumpsTo);
}

/// <param name="staging">The name of the staging system, where the fleets gather.</param>
public sealed class IncursionItem(Incursion incursion, string staging) : ConflictItem(
    (incursion.Constellation, incursion.Staging, incursion.State, incursion.Influence, incursion.HasBoss, string.Join(',', incursion.Systems)), incursion.Staging, [.. incursion.Systems.Append(incursion.Staging).Distinct()])
{
    /// <summary>Shows the staging system. <see cref="ConflictItem.Show"/> shows the constellation.</summary>
    public required ICommand ShowStaging { get; init; }

    public override string Category => Strings.TabIncursions;

    public override string Icon => Icons.Incursion;

    public override string Look => "conflict-incursion";

    public string State => WorldText.Of(incursion.State);

    public string StateLook => incursion.State switch
    {
        IncursionState.Established => "incursion-established",
        IncursionState.Mobilizing => "incursion-mobilizing",
        _ => "incursion-withdrawing",
    };

    public double Influence => incursion.Influence;

    public string InfluenceText => WorldText.Percent(incursion.Influence);

    public string Staging => Strings.Format(Strings.StagingIn, staging);

    public bool HasBoss => incursion.HasBoss;

    public override string Status => $"{State} · {InfluenceText}";

    protected override string Facts => string.Join(" · ", new[]
    {
        State, Strings.Format(Strings.IncursionInfluence, InfluenceText), Strings.Format(Strings.IncursionStaging, staging), HasBoss ? Strings.IncursionBoss : null,
    }.OfType<string>());
}

/// <summary>The progress of one side of an insurgency.</summary>
/// <param name="Count">The number of systems at the last stage.</param>
/// <param name="Goal">The number of systems needed. 0 if the server does not say.</param>
public readonly record struct InsurgencyProgress(int Count, int Goal)
{
    /// <summary>Without a goal, progress cannot be shown as a fraction.</summary>
    public bool HasGoal => Goal > 0;

    public double Part => HasGoal ? Math.Clamp((double)Count / Goal, 0, 1) : 0;

    public string Text => HasGoal ? Strings.Format(Strings.NeededSystems, Count, Goal) : Strings.Format(Strings.SystemCount, Count);
}

/// <param name="origin">The name of the system where the pirates have their base.</param>
public sealed class InsurgencyItem(Insurgency insurgency, string origin, InsurgencyProgress corruption, InsurgencyProgress suppression) : ConflictItem(
    (insurgency.Id, insurgency.Pirates, insurgency.Origin, corruption, suppression, string.Join(',', insurgency.Systems.Select(system => system.System))), insurgency.Origin,
    [.. insurgency.Systems.Select(system => system.System).Append(insurgency.Origin).Distinct()])
{
    public string Origin => origin;

    public InsurgencyProgress Corruption => corruption;

    public InsurgencyProgress Suppression => suppression;

    public override string Category => Strings.TabInsurgencies;

    public override string Icon => Icons.Insurgency;

    public override string Look => "conflict-insurgency";

    public override string Status => $"{Strings.ValueInsurgency}: {Short(corruption)} · {Strings.Suppression}: {Short(suppression)}";

    protected override string Heading => $"{Name} · {origin} · {Region}";

    protected override string Facts => corruption.HasGoal && suppression.HasGoal
        ? $"{Strings.Format(Strings.InsurgencyCorruption, corruption.Count, corruption.Goal)}\n{Strings.Format(Strings.InsurgencySuppression, suppression.Count, suppression.Goal)}"
        : $"{Strings.ValueInsurgency}: {corruption.Text}\n{Strings.Suppression}: {suppression.Text}";

    private static string Short(InsurgencyProgress progress) => progress.HasGoal ? $"{progress.Count}/{progress.Goal}" : $"{progress.Count}";
}

public sealed partial class StormItem(Storm storm, DateTimeOffset now) : ConflictItem(storm, storm.Center, [storm.Center])
{
    public Storm Storm => storm;

    public override string Category => Strings.TabStorms;

    public override string Icon => Icons.Storm;

    public override string Look => storm.Kind switch
    {
        StormKind.Electric => "storm-electric",
        StormKind.Exotic => "storm-exotic",
        StormKind.Gamma => "storm-gamma",
        _ => "storm-plasma",
    };

    public string Kind => WorldText.NameOf(storm.Kind);

    /// <summary>The storm's effect on ships.</summary>
    public string Effect => WorldText.Of(storm.Kind);

    /// <summary>How long the storm has been there.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Since), nameof(Summary))]
    public partial string Length { get; private set; } = LengthOf(storm, now);

    public string Since => Strings.Format(Strings.StormSince, Length);

    public override string Status => Kind;

    protected override string Facts => $"{Effect}\n{Since}";

    /// <summary>Calculates the length from when the storm was first seen, so that it never drifts. Raises no change while the text stays the same.</summary>
    public void Update(DateTimeOffset now) => Length = LengthOf(storm, now);

    // The player's clock may be slow.
    private static string LengthOf(Storm storm, DateTimeOffset now) => WorldText.Length(now > storm.Since ? now - storm.Since : TimeSpan.Zero);
}

/// <param name="faction">The name of the faction that holds the system.</param>
public sealed class ContestedItem(WarSystem system, string faction) : ConflictItem(system, system.System, [system.System])
{
    public WarSystem War => system;

    public string Faction => faction;

    public SKColor Colour => ValueColours.OfFaction(system.Occupier);

    public string Position => WorldText.Of(system.Position);

    public bool IsVulnerable => system.Contest == Contest.Vulnerable;

    public double Progress => system.Progress;

    public string Percent => WorldText.Percent(system.Progress);

    public override string Category => Strings.ValueWar;

    public override string Icon => Icons.Conflicts;

    public override string Look => "conflict-war";

    public override string Status => $"{Strings.Format(Strings.WarProgress, Percent)} · {faction}";

    protected override string Facts => $"{(IsVulnerable ? $"{Position} · {Strings.WarVulnerable}" : Position)}\n{Status}";
}

/// <summary>How one of the four empires is doing in faction warfare.</summary>
/// <param name="Count">The number of systems they hold.</param>
/// <param name="Taken">How many of those belong to the enemy.</param>
/// <param name="Hardest">The system that they are closest to losing.</param>
public sealed record MilitiaFacts(FactionId Faction, string Name, int Count, int Frontline, int Taken, SystemId Hardest);

/// <param name="show">Shows the most contested of their systems.</param>
public sealed partial class MilitiaItem(MilitiaFacts facts, ICommand show) : ObservableObject
{
    public MilitiaFacts Facts { get; } = facts;

    /// <summary>An image file. Null while there is none.</summary>
    [ObservableProperty]
    public partial byte[]? Logo { get; set; }

    public ICommand Show { get; } = show;

    public SKColor Colour => ValueColours.OfFaction(Facts.Faction);

    public string Systems => Strings.Format(Strings.SystemCount, Facts.Count);

    public string Frontline => $"{Strings.WarFrontline}: {Facts.Frontline}";

    public string Taken => Strings.Format(Strings.WarTaken, Facts.Taken);

    /// <summary>Everything as text.</summary>
    public string Summary => $"{Facts.Name}\n{Strings.Format(Strings.MilitiaSays, Facts.Count, Facts.Frontline, Facts.Taken)}";
}

/// <summary>One kind of conflict in the overview.</summary>
/// <param name="Count">A dash while the number is unknown.</param>
/// <param name="Text">A short description, or why nothing is known.</param>
/// <param name="Look">A style class that the theme has a colour for.</param>
public sealed record ConflictSummary(ConflictTab Tab, string Name, string Icon, string Look, string Count, string Text)
{
    public string Summary => $"{Name}: {Count}\n{Text}";
}

/// <summary>Gives a control the colour of a conflict, by way of a style class that the theme defines.</summary>
public static class ConflictLook
{
    public static readonly AttachedProperty<string?> ClassProperty = AvaloniaProperty.RegisterAttached<Control, string?>("Class", typeof(ConflictLook));

    static ConflictLook() => ClassProperty.Changed.AddClassHandler<Control, string?>((control, change) =>
    {
        if (change.OldValue.GetValueOrDefault() is { } before)
        {
            control.Classes.Remove(before);
        }

        if (change.NewValue.GetValueOrDefault() is { } name)
        {
            control.Classes.Add(name);
        }
    });

    public static string? GetClass(Control control) => control.GetValue(ClassProperty);

    public static void SetClass(Control control, string? name) => control.SetValue(ClassProperty, name);
}
