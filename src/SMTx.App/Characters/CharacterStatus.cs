using Avalonia;
using Avalonia.Controls;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Characters;

/// <summary>The parts of a character's page. Saved, so never rename one.</summary>
public enum CharacterTab
{
    Overview,

    /// <summary>What the map, the alerts and the overlay do for them.</summary>
    Map,

    /// <summary>How they travel.</summary>
    Navigation,

    /// <summary>What they allowed the app at EVE.</summary>
    Permissions,

    /// <summary>Their clones, implants and home station.</summary>
    Clones,
}

/// <summary>How the window of the characters was left.</summary>
public sealed record CharacterWindowSettings(CharacterTab Tab = CharacterTab.Overview);

/// <summary>Which characters the window lists.</summary>
public enum CharacterFilter
{
    All,
    SignedIn,
    Running,
    Attention,
}

/// <summary>Whether EVE lets the app ask about a character. It says nothing about their client.</summary>
public enum SignInState
{
    None,
    SignedIn,

    /// <summary>EVE no longer accepts the sign-in.</summary>
    Expired,

    /// <summary>The sign-in is there, but EVE does not answer.</summary>
    Unavailable,
}

/// <summary>Whether the EVE client of a character runs.</summary>
public enum ClientState
{
    Unknown,
    Running,
    Closed,
}

public enum PermissionState
{
    Allowed,
    Missing,

    /// <summary>It was allowed, but the whole sign-in no longer counts.</summary>
    Expired,

    /// <summary>EVE has not said since the app started.</summary>
    Unknown,
}

public enum StatusTone
{
    Idle,
    Good,

    /// <summary>It is on its way.</summary>
    Updating,
    Attention,
    Error,
}

/// <summary>How something is doing: in words, with an icon of its own, and only then with a colour.</summary>
public sealed record Status(string Text, string Icon, StatusTone Tone)
{
    public static Status Switch(bool isOn) => isOn ? new(Strings.SwitchedOn, Icons.Clear, StatusTone.Good) : new(Strings.SwitchedOff, Icons.Avoid, StatusTone.Idle);
}

/// <summary>Something that a character can allow the app.</summary>
/// <param name="About">What it is for.</param>
public sealed record CharacterPermission(string Name, string About, PermissionState State)
{
    public Status Status { get; } = State switch
    {
        PermissionState.Allowed => new(Strings.PermissionGiven, Icons.Clear, StatusTone.Good),
        PermissionState.Missing => new(Strings.PermissionMissing, Icons.Avoid, StatusTone.Idle),
        PermissionState.Expired => new(Strings.PermissionExpired, Icons.Alerts, StatusTone.Attention),
        _ => new(Strings.PermissionUnknown, Icons.Clock, StatusTone.Idle),
    };
}

/// <summary>Gives a control the class for the tone of a status.</summary>
public static class StatusLook
{
    public static readonly AttachedProperty<StatusTone?> ToneProperty = AvaloniaProperty.RegisterAttached<Control, StatusTone?>("Tone", typeof(StatusLook));

    static StatusLook() => ToneProperty.Changed.AddClassHandler<Control, StatusTone?>((control, change) =>
    {
        foreach (var tone in Enum.GetValues<StatusTone>())
        {
            control.Classes.Set(NameOf(tone), change.NewValue.GetValueOrDefault() == tone);
        }
    });

    public static StatusTone? GetTone(Control control) => control.GetValue(ToneProperty);

    public static void SetTone(Control control, StatusTone? tone) => control.SetValue(ToneProperty, tone);

    private static string NameOf(StatusTone tone) => tone switch
    {
        StatusTone.Good => "status-good",
        StatusTone.Updating => "status-updating",
        StatusTone.Attention => "status-attention",
        StatusTone.Error => "status-error",
        _ => "status-idle",
    };
}
