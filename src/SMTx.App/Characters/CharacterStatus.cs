using Avalonia;
using Avalonia.Controls;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Characters;

/// <summary>The parts of a character's page. Saved in the settings, so never rename one.</summary>
public enum CharacterTab
{
    Overview,

    /// <summary>The character's map, alert and overlay options.</summary>
    Map,

    /// <summary>How the character travels.</summary>
    Navigation,

    /// <summary>The permissions the character has granted the app at EVE.</summary>
    Permissions,

    /// <summary>The character's clones, implants and home station.</summary>
    Clones,
}

/// <summary>The state in which the characters window was left.</summary>
public sealed record CharacterWindowSettings(CharacterTab Tab = CharacterTab.Overview);

/// <summary>Which characters are listed in the window.</summary>
public enum CharacterFilter
{
    All,
    SignedIn,
    Running,
    Attention,
}

/// <summary>Whether EVE lets the app request a character's data. Says nothing about their client.</summary>
public enum SignInState
{
    None,
    SignedIn,

    /// <summary>EVE no longer accepts the sign-in.</summary>
    Expired,

    /// <summary>The character is signed in, but EVE is not responding.</summary>
    Unavailable,
}

/// <summary>Whether a character's EVE client is running.</summary>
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

    /// <summary>The permission was granted, but the sign-in as a whole is no longer valid.</summary>
    Expired,

    /// <summary>EVE has not reported this since the app started.</summary>
    Unknown,
}

public enum StatusTone
{
    Idle,
    Good,

    /// <summary>An update is on its way.</summary>
    Updating,
    Attention,
    Error,
}

/// <summary>A status, shown in words and with its own icon, and only then with a colour.</summary>
public sealed record Status(string Text, string Icon, StatusTone Tone)
{
    public static Status Switch(bool isOn) => isOn ? new(Strings.SwitchedOn, Icons.Clear, StatusTone.Good) : new(Strings.SwitchedOff, Icons.Avoid, StatusTone.Idle);
}

/// <summary>A permission that a character can grant the app.</summary>
/// <param name="About">What the permission is for.</param>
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

/// <summary>Gives a control the style class for a status's tone.</summary>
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
