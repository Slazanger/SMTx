using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;

namespace SMTx.App.Characters;

// A character's status, for the list, the page heading and the summary.
public sealed partial class CharacterItem
{
    private (bool IsFollowed, string? Update) _looked;

    /// <summary>Only the character's location.</summary>
    public string Location => _now.SystemIn(maps);

    /// <summary>The character's system and its region.</summary>
    public string Whereabouts => _now.System is { } system ? $"{Location} · {maps.Data[maps.Data[system].Region].Name.In(maps.Language)}" : Location;

    /// <summary>Whether the character is somewhere that can be shown on a map.</summary>
    public bool HasLocation => _now.System is not null;

    public SignInState SignIn => !IsSignedIn ? SignInState.None : IsLost ? SignInState.Expired : signIn.IsUnanswered(_now.Id!.Value) ? SignInState.Unavailable : SignInState.SignedIn;

    /// <summary>A character who is only signed in may be playing on another computer, so only EVE can say that their client is closed.</summary>
    public ClientState Client => _now.IsOnline ? ClientState.Running
        : _now.LastSeen == default && !(_now.Id is { } id && signIn.KnowsPresenceOf(id)) ? ClientState.Unknown : ClientState.Closed;

    public Status SignInStatus => SignIn switch
    {
        SignInState.SignedIn => new(Strings.SignedIn, Icons.Key, StatusTone.Good),
        SignInState.Expired => new(Strings.SignInAgain, Icons.Alerts, StatusTone.Attention),
        SignInState.Unavailable => new(Strings.SignInNoAnswer, Icons.SourceStale, StatusTone.Error),
        _ => new(Strings.NotSignedIn, Icons.KeyOff, StatusTone.Idle),
    };

    public Status ClientStatus => Client switch
    {
        ClientState.Running => new(Strings.ClientRunning, Icons.ClientRunning, StatusTone.Good),
        ClientState.Closed => new(Strings.ClientClosed, Icons.ClientClosed, StatusTone.Idle),
        _ => new(Strings.ClientUnknown, Icons.ClientUnknown, StatusTone.Idle),
    };

    public Status TrackingStatus => IsFollowed ? new(WithPin(Strings.TrackingFollowed), Icons.Locate, StatusTone.Good)
        : IsActive ? new(WithPin(Strings.TrackingActive), Icons.Locate, StatusTone.Idle)
        : new(WithPin(Strings.TrackingNone), Icons.SourceOff, StatusTone.Idle);

    public Status AlertStatus => Status.Switch(Alerts);

    public Status OverlayStatus => Status.Switch(HasOverlay);

    public Status DangerStatus => Status.Switch(DangerZone) with { Text = DangerZone ? Strings.Format(Strings.JumpsCount, Settings.DangerJumps) : Strings.SwitchedOff };

    /// <summary>Everything the list row shows with icons, as text.</summary>
    public string Summary => string.Join("\n", new[] { Name, Location, SignInStatus.Text, ClientStatus.Text, TrackingStatus.Text, HasWarning ? Strings.CharacterWarned : null }.OfType<string>());

    /// <summary>Whether the visible map follows the character. Turning this off leaves them active.</summary>
    public bool IsFollowed
    {
        get => IsActive && maps.Map(maps.Active).IsFollowing;
        set
        {
            if (value == IsFollowed)
            {
                return;
            }

            if (value)
            {
                Follow();
            }
            else
            {
                maps.Map(maps.Active).IsFollowing = false;
            }

            Look();
        }
    }

    /// <summary>When the logs or EVE last reported something about the character. Null if they never have.</summary>
    public string? LastUpdate
    {
        get
        {
            var time = _now.LastSeen;
            if (_now.Id is { } id && signIn.LocatedAt(id) is { } located && located > time)
            {
                time = located;
            }

            return time == default ? null : $"{Strings.Format(Strings.TimeAgo, WorldText.Length(live.Now > time ? live.Now - time : TimeSpan.Zero))} · {Strings.Format(Strings.EveTime, WorldText.Eve(time))}";
        }
    }

    /// <summary>Whether something here needs the player's attention.</summary>
    public bool NeedsAttention => HasWarning || SignIn is SignInState.Expired or SignInState.Unavailable;

    /// <summary>What needs the player's attention. Null if nothing does.</summary>
    public string? Attention => SignIn is SignInState.Expired or SignInState.Unavailable ? SignInStatus.Text : HasWarning ? Strings.CharacterWarned : null;

    /// <summary>Whether signing in again would help.</summary>
    public bool CanSignInAgain => IsLost && signIn.HasInternet;

    /// <summary>The character's route options, and whether they are their own.</summary>
    public string RouteOptionsText => HasOwnRouteOptions ? Strings.Format(Strings.OwnValue, Mode?.Name) : SharedRouteOptionsText;

    public string ShipInUse => HasOwnShip ? Strings.Format(Strings.OwnValue, Strings.Format(Strings.ShipAndSkill, Ship?.Name, Jumps.Skill)) : SharedShipText;

    public string PermissionsText => Strings.Format(Strings.PermissionsCount, Permissions.Count(permission => permission.State == PermissionState.Allowed), Permissions.Length);

    public bool HasSelectedSystem => navigation.Selected is not null;

    // This is the system selected in every panel.
    public string DestinationText => HasSelectedSystem ? $"{Strings.SetDestination}: {actions.Name}" : Strings.SetDestination;

    public string WaypointText => HasSelectedSystem ? $"{Strings.AddWaypoint}: {actions.Name}" : Strings.AddWaypoint;

    public bool HasRoute => travel.Routes.HasStops(Name);

    /// <summary>The visible part of the page, which is the same for every character. All parts read the same data, so switching requests nothing.</summary>
    public CharacterTab Tab
    {
        get => settings.Current.CharacterWindow.Tab;
        set
        {
            if (value != Tab)
            {
                settings.Change(s => s with { CharacterWindow = s.CharacterWindow with { Tab = value } });
                foreach (string name in new[] { nameof(Tab), nameof(IsOverview), nameof(IsMap), nameof(IsNavigation), nameof(IsClones), nameof(IsPermissions) })
                {
                    OnPropertyChanged(name);
                }
            }
        }
    }

    // For the buttons. A button being released is ignored: only the one being pressed counts.
    public bool IsOverview
    {
        get => Tab == CharacterTab.Overview;
        set => Tab = value ? CharacterTab.Overview : Tab;
    }

    public bool IsMap
    {
        get => Tab == CharacterTab.Map;
        set => Tab = value ? CharacterTab.Map : Tab;
    }

    public bool IsNavigation
    {
        get => Tab == CharacterTab.Navigation;
        set => Tab = value ? CharacterTab.Navigation : Tab;
    }

    public bool IsClones
    {
        get => Tab == CharacterTab.Clones;
        set => Tab = value ? CharacterTab.Clones : Tab;
    }

    public bool IsPermissions
    {
        get => Tab == CharacterTab.Permissions;
        set => Tab = value ? CharacterTab.Permissions : Tab;
    }

    /// <summary>The text read by a screen reader.</summary>
    public override string ToString() => Name;

    /// <summary>There is no event for the player moving the map away, or for a minute passing.</summary>
    internal void Look()
    {
        var now = (IsFollowed, LastUpdate);
        if (now != _looked)
        {
            _looked = now;
            foreach (string name in new[] { nameof(IsFollowed), nameof(TrackingStatus), nameof(LastUpdate), nameof(LastCloneJump), nameof(Summary), nameof(Facts) })
            {
                OnPropertyChanged(name);
            }
        }
    }

    /// <summary>Called when a different system is selected.</summary>
    internal void LookAtSelection()
    {
        OnPropertyChanged(nameof(HasSelectedSystem));
        OnPropertyChanged(nameof(DestinationText));
        OnPropertyChanged(nameof(WaypointText));
    }

    private string WithPin(string text) => IsPinned ? $"{text} ({Strings.Pinned})" : text;
}
