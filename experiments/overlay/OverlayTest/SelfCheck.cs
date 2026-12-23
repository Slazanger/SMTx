using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace OverlayTest;

/// <summary>Checks the overlay on Windows from what is really on screen, above a window of another process.</summary>
internal static partial class SelfCheck
{
    public static Window CreateTarget(PixelPoint position)
    {
        var target = new TargetWindow("target") { Position = position };
        target.Clicked += () => Console.WriteLine("clicked");
        target.Opened += (_, _) => Console.WriteLine($"ready {target.TryGetPlatformHandle()!.Handle}");
        _ = Task.Run(() =>
        {
            while (Console.ReadLine() is { } command)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (command == "fullscreen")
                    {
                        target.WindowState = WindowState.FullScreen;
                    }
                });
            }

            Dispatcher.UIThread.Post(target.Close); // the parent has gone
        });
        return target;
    }

    public static async Task<bool> RunAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("The self-check only runs on Windows. Run without options and follow the steps in the window.");
            return false;
        }

        int clicks = 0;
        nint targetHandle = 0;
        using var target = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--target")
        {
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
        })!;
        target.OutputDataReceived += (_, line) =>
        {
            if (line.Data == "clicked")
            {
                Interlocked.Increment(ref clicks);
            }
            else if (line.Data?.StartsWith("ready ", StringComparison.Ordinal) == true)
            {
                targetHandle = nint.Parse(line.Data[6..]);
            }
        };
        target.BeginOutputReadLine();
        bool passed = true;
        void Report(string what, bool ok, string detail = "")
        {
            passed &= ok;
            Console.WriteLine($"{(ok ? "pass" : "FAIL")}  {what}{(detail == "" ? "" : $" ({detail})")}");
        }

        GetCursorPos(out var mouse);
        try
        {
            for (int i = 0; i < 50 && targetHandle == 0; i++)
            {
                await Task.Delay(100);
            }

            var overlay = new OverlayWindow { Position = new(500, 300) };
            overlay.Show();
            await Task.Delay(1200);
            nint overlayHandle = overlay.TryGetPlatformHandle()!.Handle;
            var red = overlay.PointToScreen(new(90, 120));
            var clear = overlay.PointToScreen(new(270, 120));
            var outside = overlay.PointToScreen(new(90, 200));

            Report("before: the overlay takes clicks", WindowAt(red) == overlayHandle);
            Console.WriteLine($"      {ClickThrough.Set(overlay, on: true)}");
            await Task.Delay(400);
            var blue = TargetWindow.Colour;
            var mixed = Color.FromRgb((byte)((blue.R + 255) / 2), (byte)(blue.G / 2), (byte)(blue.B / 2));
            Report("transparent: the empty half shows the window behind", Near(PixelAt(clear), blue), $"{PixelAt(clear)}");
            Report("transparent: the red half is mixed with it", Near(PixelAt(red), mixed), $"{PixelAt(red)}, expected {mixed}");
            Report("click-through: Windows finds the window behind", WindowAt(red) == targetHandle && WindowAt(clear) == targetHandle);

            if (WindowAt(outside) == targetHandle)
            {
                Click(outside);
                await Task.Delay(500);
                Report("on top: stays above a window that was clicked", GetForegroundWindow() == targetHandle && Near(PixelAt(red), mixed));
            }

            int before = clicks;
            if (WindowAt(red) == targetHandle)
            {
                Click(red);
                await Task.Delay(500);
            }

            Report("click-through: a real click reaches the window behind", clicks == before + 1);
            Report("the overlay did not take the focus", GetForegroundWindow() == targetHandle);

            target.StandardInput.WriteLine("fullscreen");
            await Task.Delay(1500);
            Report("on top: stays above a borderless full-screen window", Near(PixelAt(red), mixed), $"{PixelAt(red)}");
            overlay.Close();
        }
        finally
        {
            SetCursorPos(mouse.X, mouse.Y);
            target.StandardInput.Close();
            if (!target.WaitForExit(3000))
            {
                target.Kill();
            }
        }

        return passed;
    }

    private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) < 6 && Math.Abs(a.G - b.G) < 6 && Math.Abs(a.B - b.B) < 6;

    private static nint WindowAt(PixelPoint at) => GetAncestor(WindowFromPoint(new Point32 { X = at.X, Y = at.Y }), 2);

    private static Color PixelAt(PixelPoint at)
    {
        nint screen = GetDC(0);
        uint value = GetPixel(screen, at.X, at.Y);
        ReleaseDC(0, screen);
        return Color.FromRgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));
    }

    private static void Click(PixelPoint at)
    {
        SetCursorPos(at.X, at.Y);
        mouse_event(2, 0, 0, 0, 0);
        mouse_event(4, 0, 0, 0, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X, Y;
    }

    [LibraryImport("user32")] private static partial nint WindowFromPoint(Point32 point);
    [LibraryImport("user32")] private static partial nint GetAncestor(nint window, uint flags);
    [LibraryImport("user32")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32")] private static partial int GetCursorPos(out Point32 point);
    [LibraryImport("user32")] private static partial int SetCursorPos(int x, int y);
    [LibraryImport("user32")] private static partial void mouse_event(uint flags, int x, int y, uint data, nuint extra);
    [LibraryImport("user32")] private static partial nint GetDC(nint window);
    [LibraryImport("user32")] private static partial int ReleaseDC(nint window, nint dc);
    [LibraryImport("gdi32")] private static partial uint GetPixel(nint dc, int x, int y);
}
