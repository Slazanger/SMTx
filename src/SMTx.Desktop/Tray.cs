using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using SMTx.App;
using SMTx.App.Resources;

namespace SMTx.Desktop;

/// <summary>The app's picture in the tray, through Avalonia, which knows the trays of all three systems.</summary>
/// <param name="isThere">Whether there is a tray right now.</param>
internal sealed class Tray(Func<bool> isThere) : ITray
{
    private const int Size = 64;

    public IDisposable? Show(string openText, string quitText, Action open, Action quit)
    {
        if (Application.Current is not { } app || !isThere())
        {
            return null;
        }

        var openItem = new NativeMenuItem(openText);
        openItem.Click += (_, _) => open();
        var quitItem = new NativeMenuItem(quitText);
        quitItem.Click += (_, _) => quit();
        using var picture = new MemoryStream(AppPicture.Draw(Size));
        var icon = new TrayIcon { Icon = new WindowIcon(picture), ToolTipText = Strings.AppName, Menu = [openItem, new NativeMenuItemSeparator(), quitItem], IsVisible = true };
        icon.Clicked += (_, _) => open();

        // Avalonia makes the picture only for icons that belong to the application.
        TrayIcon.SetIcons(app, [icon]);
        if (icon.NativeMenuExporter is null)
        {
            TrayIcon.SetIcons(app, null);
            return null;
        }

        return new Picture(app);
    }

    private sealed class Picture(Application app) : IDisposable
    {
        public void Dispose() => TrayIcon.SetIcons(app, null);
    }
}

/// <summary>Whether a Linux desktop has a tray. Some, such as plain GNOME, have none.</summary>
internal static class LinuxTray
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private static readonly (string Program, string[] Arguments)[] Ways =
    [
        ("busctl", ["--user", "call", "org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s", "org.kde.StatusNotifierWatcher"]),
        ("dbus-send", ["--session", "--print-reply", "--dest=org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus.NameHasOwner", "string:org.kde.StatusNotifierWatcher"]),
        ("gdbus", ["call", "--session", "--dest", "org.freedesktop.DBus", "--object-path", "/org/freedesktop/DBus", "--method", "org.freedesktop.DBus.NameHasOwner", "org.kde.StatusNotifierWatcher"]),
    ];

    /// <summary>Null if there is no tray, or nothing that could tell.</summary>
    public static Tray? Find() => IsThere() ? new(IsThere) : null;

    /// <summary>Asks the desktop. No by default: a window that hides without a tray would be lost.</summary>
    internal static bool IsThere()
    {
        foreach (var (name, arguments) in Ways)
        {
            if (Commands.Find(name) is { } program && Ask(program, arguments) is { } answer)
            {
                return answer.Contains("true", StringComparison.Ordinal);
            }
        }

        return false;
    }

    private static string? Ask(string program, string[] arguments)
    {
        var process = Commands.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
        try
        {
            // The answer is one short line, so it never fills the pipe.
            return process?.WaitForExit(Patience) == true && process.ExitCode == 0 ? process.StandardOutput.ReadToEnd() : null;
        }
        finally
        {
            Commands.Stop(ref process);
        }
    }
}
