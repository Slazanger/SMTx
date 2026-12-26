using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Routes;
using SMTx.Eve.SignIn;

namespace SMTx.App.Characters;

/// <summary>One of the player's characters: what is known about them, and what the player chose for them.</summary>
public sealed partial class CharacterItem(
    Character character, LiveData live, WorldData world, SignInService signIn, TravelService travel, OverlayService? overlays, MapWorkspace maps, Navigation navigation, SettingsService settings) : ObservableObject
{
    private Character _now = character;
    private ImmutableArray<Fact> _facts = [], _permissions = [];

    public string Name => _now.Name;

    /// <summary>Where they are, and whether their client runs.</summary>
    public string Place => _now.PlaceIn(maps);

    /// <summary>Null while there is none, or for somebody whose number is not known.</summary>
    public byte[]? Portrait => _now.Id is { } id ? world.PortraitOf(id) : null;

    public bool IsSignedIn => signIn.IsSignedIn(_now.Id);

    /// <summary>EVE no longer accepts the sign-in.</summary>
    public bool IsLost => signIn.IsLost(_now.Id);

    public string SignInText => IsLost ? Strings.SignInAgain : Strings.SignedIn;

    /// <summary>What the player can do at the sign-in: sign them in, or choose what they allow. Null without the internet.</summary>
    public string? SignInAction => !signIn.HasInternet ? null : IsSignedIn && !IsLost ? Strings.ChangePermissions : Strings.SignIn;

    public bool IsActive => live.Active == Name;

    public string ActiveText => IsPinned ? $"{Strings.ActiveCharacter} ({Strings.Pinned})" : Strings.ActiveCharacter;

    public bool HasWarning => live.HasWarning(Name);

    /// <summary>What is known about them. The same list as before while nothing in it changed, so that the view stays as it is.</summary>
    public ImmutableArray<Fact> Facts => _facts = Keep(_facts, FindFacts());

    /// <summary>What they allowed the app at the sign-in. Empty while that is not known.</summary>
    public ImmutableArray<Fact> Permissions => _permissions = Keep(_permissions, FindPermissions());

    public bool HasPermissions => !Permissions.IsEmpty;

    /// <summary>They stay the active one.</summary>
    public bool IsPinned
    {
        get => live.Pinned == Name;
        set
        {
            if (value != IsPinned)
            {
                live.Pin(value ? Name : null);
            }
        }
    }

    public string PinText => Strings.Format(Strings.PinCharacter, Name);

    public bool DangerZone
    {
        get => Settings.DangerZone;
        set => Change(Settings with { DangerZone = value });
    }

    // A number box gives null while it is empty.
    public decimal? DangerJumps
    {
        get => Settings.DangerJumps;
        set
        {
            if (value is { } jumps)
            {
                Change(Settings with { DangerJumps = (int)Math.Clamp(jumps, 0, CharacterSettings.MostJumps) });
            }
        }
    }

    /// <summary>Whether alerts may be about this character.</summary>
    public bool Alerts
    {
        get => Settings.Alerts;
        set => Change(Settings with { Alerts = value });
    }

    /// <summary>They have a ship and a skill for jumps of their own, which start as what everybody shares.</summary>
    public bool HasOwnShip
    {
        get => Settings.Jumps is not null;
        set => Change(Settings with { Jumps = value ? Settings.Jumps ?? SharedJumps : null });
    }

    public string OwnShipText => Strings.Format(Strings.OwnShipFor, Name);

    public string SharedShipText => Strings.Format(Strings.SameAsAll, Strings.Format(Strings.ShipAndSkill, TravelText.Of(SharedJumps.Ship), SharedJumps.Skill));

    public IReadOnlyList<Choice<JumpClass>> Ships { get; } = TravelText.Ships;

    public Choice<JumpClass>? Ship
    {
        get => Ships.First(choice => choice.Value == Jumps.Ship);
        set
        {
            // A box sets null while it goes away. That is not a choice.
            if (value is not null && HasOwnShip)
            {
                Change(Settings with { Jumps = Jumps with { Ship = value.Value } });
            }
        }
    }

    public decimal? Skill
    {
        get => Jumps.Skill;
        set
        {
            if (value is { } skill && HasOwnShip)
            {
                Change(Settings with { Jumps = Jumps with { Skill = (int)Math.Clamp(skill, 0, JumpDrive.BestSkill) } });
            }
        }
    }

    /// <summary>They have route options of their own, which start as what everybody shares.</summary>
    public bool HasOwnWay
    {
        get => Settings.Way is not null;
        set => Change(Settings with { Way = value ? Settings.Way ?? SharedWay : null });
    }

    public string OwnWayText => Strings.Format(Strings.OwnWayFor, Name);

    public string SharedWayText => Strings.Format(Strings.SameAsAll, TravelText.Of(SharedWay.Mode));

    public IReadOnlyList<Choice<RouteMode>> Modes { get; } = TravelText.Modes;

    public Choice<RouteMode>? Mode
    {
        get => Modes.First(choice => choice.Value == Way.Mode);
        set
        {
            if (value is not null)
            {
                ChangeWay(way => way with { Mode = value.Value });
            }
        }
    }

    public IReadOnlyList<Choice<HoleSize>> Sizes { get; } = TravelText.Sizes;

    /// <summary>What has to fit through a wormhole.</summary>
    public Choice<HoleSize>? Size
    {
        get => Sizes.First(choice => choice.Value == Way.Ship);
        set
        {
            if (value is not null)
            {
                ChangeWay(way => way with { Ship = value.Value });
            }
        }
    }

    public bool AroundDanger
    {
        get => Way.AroundDanger;
        set => ChangeWay(way => way with { AroundDanger = value });
    }

    public bool Bridges
    {
        get => Way.Bridges;
        set => ChangeWay(way => way with { Bridges = value });
    }

    public bool Thera
    {
        get => Way.Thera;
        set => ChangeWay(way => way with { Thera = value });
    }

    public bool Turnur
    {
        get => Way.Turnur;
        set => ChangeWay(way => way with { Turnur = value });
    }

    public bool Zarzakh
    {
        get => Way.Zarzakh;
        set => ChangeWay(way => way with { Zarzakh = value });
    }

    public bool HasOverlays => overlays is not null;

    /// <summary>The overlay that stays with this character is open.</summary>
    public bool HasOverlay
    {
        get => overlays?.IsOpen(Name) == true;
        set
        {
            if (overlays is not null && value != HasOverlay)
            {
                overlays.Toggle(Name);
            }
        }
    }

    public static decimal MostJumps => CharacterSettings.MostJumps;

    public static decimal BestSkill => JumpDrive.BestSkill;

    private CharacterSettings Settings => live.SettingsOf(Name);

    private TravelSettings Shared => settings.Current.Travel ?? new();

    private OwnJumps SharedJumps => Shared.Jumps is { } jumps ? new(jumps.Ship, jumps.Skill) : new(new JumpSettings().Ship, new JumpSettings().Skill);

    private OwnJumps Jumps => Settings.Jumps ?? SharedJumps;

    private OwnWay SharedWay => Shared.Own;

    private OwnWay Way => Settings.Way ?? SharedWay;

    public void Update(Character character)
    {
        _now = character;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Their route may be another.</summary>
    internal void LookAtRoute() => OnPropertyChanged(nameof(Facts));

    /// <summary>Makes this the active character, and the map follow it from now on.</summary>
    [RelayCommand]
    private void Follow()
    {
        live.Activate(Name);
        if (_now.System is { } system)
        {
            navigation.Select(system);
        }

        maps.Map(maps.Active).IsFollowing = true;
    }

    [RelayCommand]
    private void ClearWarning() => live.ClearWarning(Name);

    [RelayCommand]
    private Task SignOut() => _now.Id is { } id ? signIn.SignOutAsync(id) : Task.CompletedTask;

    /// <summary>Opens everything about this character in the window.</summary>
    [RelayCommand]
    private void Manage() => navigation.ShowCharacters(Name);

    [RelayCommand]
    private void ShowSignIn() => navigation.ShowCharacters(CharacterWindowViewModel.SignInPage);

    private static ImmutableArray<Fact> Keep(ImmutableArray<Fact> before, ImmutableArray<Fact> now) => before.SequenceEqual(now) ? before : now;

    private ImmutableArray<Fact> FindFacts()
    {
        var facts = ImmutableArray.CreateBuilder<Fact>();
        facts.Add(new(Strings.CharacterPlace, Place));
        if (_now.Id is { } id && world.AffiliationOf(id) is { } affiliation)
        {
            facts.Add(new(Strings.OrderCorporation, world.NameOf(affiliation.Corporation.Value) ?? Strings.UnknownName));
            if (affiliation.Alliance is { } alliance)
            {
                facts.Add(new(Strings.OrderAlliance, world.NameOf(alliance) ?? Strings.UnknownName));
            }
        }

        if (travel.Routes.StopsOf(Name) is [.., var last])
        {
            var route = travel.RouteOf(Name);
            facts.Add(new(Strings.CharacterDestination, route.Jumps > 0 ? $"{maps.Name(last)} · {Strings.Format(Strings.JumpsCount, route.Jumps)}" : maps.Name(last)));
        }

        facts.Add(new(Strings.CharacterSignIn, IsSignedIn ? SignInText : Strings.NotSignedIn));
        return facts.ToImmutable();
    }

    private ImmutableArray<Fact> FindPermissions()
    {
        if (_now.Id is not { } id || IsLost || signIn.PermissionsOf(id) is not { } allowed)
        {
            return [];
        }

        return
        [
            Say(Strings.PermissionPlace, [.. Scopes.Always]), Say(Strings.PermissionContacts, [.. Scopes.Standings]), Say(Strings.SignInWaypoints, Scopes.Waypoints),
            Say(Strings.SignInStructures, [.. Scopes.Structures]), Say(Strings.SignInFleet, Scopes.Fleet),
        ];

        Fact Say(string what, params string[] scopes) => new(what, scopes.All(allowed.Contains) ? Strings.PermissionGiven : Strings.PermissionMissing);
    }

    private void ChangeWay(Func<OwnWay, OwnWay> change)
    {
        if (HasOwnWay)
        {
            Change(Settings with { Way = change(Way) });
        }
    }

    private void Change(CharacterSettings changed)
    {
        if (changed != Settings)
        {
            settings.ChangeCharacter(Name, _ => changed);
            OnPropertyChanged(string.Empty);
        }
    }
}
