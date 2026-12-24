using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using SkiaSharp;
using SMTx.App;
using SMTx.App.Panels;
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
        using var picture = new MemoryStream(Draw());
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

    /// <summary>The map symbol of the app on a dark disc, which shows on light and dark bars.</summary>
    internal static byte[] Draw()
    {
        using var surface = SKSurface.Create(new SKImageInfo(Size, Size));
        var canvas = surface.Canvas;
        using var disc = new SKPaint { Color = new SKColor(0x16, 0x20, 0x2C), IsAntialias = true };
        using var ink = new SKPaint { Color = new SKColor(0x5A, 0xC8, 0xFA), IsAntialias = true };
        using var symbol = SKPath.ParseSvgPathData(Icons.Map);
        canvas.DrawCircle(Size / 2f, Size / 2f, Size / 2f, disc);
        canvas.Translate(Size / 2f, Size / 2f);
        canvas.Scale(Size * 0.68f / 24);
        canvas.Translate(-symbol.Bounds.MidX, -symbol.Bounds.MidY);
        canvas.DrawPath(symbol, ink);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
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
