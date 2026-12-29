using System.Collections.Immutable;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Eve.SignIn;

namespace SMTx.App.Characters;

/// <param name="Text">Its slot and name.</param>
/// <param name="Slot">Stands in for the picture. Empty for special ones that have none in the game.</param>
/// <param name="Picture">Null while it is not there.</param>
public sealed record ImplantItem(string Text, string Slot, byte[]? Picture);

/// <summary>What is in one head, by slot.</summary>
public sealed record ImplantSet(ImmutableArray<ImplantItem> Items)
{
    public bool IsEmpty => Items.IsEmpty;

    /// <summary>One on each line, for reading without a mouse and for copying.</summary>
    public string Names => string.Join('\n', Items.Select(item => item.Text));

    // The compiler's own would call two lists with the same implants different.
    public bool Equals(ImplantSet? other) => other is not null && Items.SequenceEqual(other.Items);

    public override int GetHashCode() => Names.GetHashCode(StringComparison.Ordinal);
}

/// <summary>A clone, or the home station, as the page shows it.</summary>
/// <param name="Title">What the player called the clone, or else where it is.</param>
/// <param name="Place">Where it is. Null if the title says so.</param>
/// <param name="Implants">Null where there is nothing to say about them.</param>
/// <param name="System">Null if it is not known, or not on the map.</param>
public sealed record CloneItem(string Title, string? Place, ImplantSet? Implants, SystemId? System);

// Where a character wakes up, and which implants wait in which clone.
public sealed partial class CharacterItem
{
    private ImmutableArray<CloneItem> _jumpClones = [];
    private ImplantSet? _implantsNow;

    /// <summary>EVE told about the clones.</summary>
    public bool HasClones => Clones is not null;

    /// <summary>Why there is nothing to see. Null if there is.</summary>
    public string? ClonesMissing => HasClones ? null
        : !IsSignedIn ? Strings.PermissionsNone
        : IsLost ? Strings.SignInAgain
        : NeedsClonePermission ? Strings.ClonesNeedSignIn
        : signIn.CloneStatusOf(_now.Id!.Value).State == SourceState.Unavailable ? Strings.SignInNoAnswer : Strings.ClonesWaiting;

    /// <summary>They are signed in, but did not allow this.</summary>
    public bool NeedsClonePermission => !HasClones && _now.Id is { } id && signIn.PermissionsOf(id) is { } allowed && !Scopes.Clones.All(allowed.Contains);

    /// <summary>Where they wake up after losing the pod.</summary>
    public CloneItem? Home => Clones?.Home is { } home ? new(NameOf(home), null, null, SystemOf(home)) : null;

    /// <summary>The same as before while nothing in it changed.</summary>
    public ImplantSet? ImplantsNow
    {
        get
        {
            var now = Clones is { } clones ? Show(clones.Implants) : null;
            return _implantsNow = now == _implantsNow ? _implantsNow : now;
        }
    }

    /// <summary>The same list as before while nothing in it changed.</summary>
    public ImmutableArray<CloneItem> JumpClones => _jumpClones = Keep(_jumpClones, FindJumpClones());

    public string JumpClonesText => $"{Strings.JumpClones} ({JumpClones.Length})";

    public bool HasNoJumpClones => HasClones && JumpClones.IsEmpty;

    public string? LastCloneJump => Clones?.LastJump is { } jump
        ? $"{Strings.LastCloneJump}: {Strings.Format(Strings.TimeAgo, WorldText.Length(live.Now > jump ? live.Now - jump : TimeSpan.Zero))}" : null;

    private CloneState? Clones => _now.Id is { } id ? signIn.ClonesOf(id) : null;

    [RelayCommand]
    private void ShowSystem(SystemId? system)
    {
        if (system is { } known)
        {
            navigation.ShowSystem(known);
        }
    }

    private ImmutableArray<CloneItem> FindJumpClones() => Clones is not { } clones ? [] :
    [
        .. clones.Jumps.Select(clone => clone.Name is { } name
            ? new CloneItem(name, NameOf(clone.Place), Show(clone.Implants), SystemOf(clone.Place))
            : new CloneItem(NameOf(clone.Place), null, Show(clone.Implants), SystemOf(clone.Place)))
            .OrderBy(clone => clone.Title, StringComparer.CurrentCultureIgnoreCase),
    ];

    private string NameOf(ClonePlace place) => maps.Data.FindStation(place.Id) is { } station ? station.NameIn(maps.Language, maps.Data[station.System].Name)
        : place.IsStructure ? place.Name ?? Strings.StructureUnnamed
        : world.NameOf(place.Id) ?? Strings.UnknownName;

    private SystemId? SystemOf(ClonePlace place) => (maps.Data.FindStation(place.Id)?.System ?? place.System) is { } system && maps.Data.Find(system) is not null ? system : null;

    private ImplantSet Show(ImmutableArray<ImplantId> implants) => new(
    [
        .. implants.Select(id => (Id: id, Implant: world.Implants.Find(id))).OrderBy(found => found.Implant?.Slot ?? int.MaxValue).Select(found => found.Implant switch
        {
            // Newer than the app.
            null => new ImplantItem(world.NameOf(found.Id.Value) ?? Strings.UnknownName, "", world.IconOf(found.Id)),
            { Slot: >= 1 and <= ImplantData.Slots } known => new(Strings.Format(Strings.ImplantSlot, known.Slot, known.Name.In(maps.Language)), $"{known.Slot}", world.IconOf(found.Id)),
            var special => new(special.Name.In(maps.Language), "", world.IconOf(found.Id)),
        }),
    ]);
}
