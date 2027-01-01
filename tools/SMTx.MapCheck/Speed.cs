using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.OpenGL;
using Avalonia.Themes.Fluent;
using SkiaSharp;
using SMTx.App.Maps;
using SMTx.Core.Maps;
using SMTx.Map;
using LayoutKind = SMTx.Map.LayoutKind;

namespace SMTx.MapCheck;

/// <summary>Moves the app's own map control around in a window and times every frame.</summary>
internal static class Speed
{
    private const double Seconds = 4;

    private static readonly (string Name, LayoutKind Layout, Action<MapNavigator, double> Move)[] Cases =
    [
        ("Pan, whole map", LayoutKind.Schematic, (map, time) => Pan(map, time, 1)),
        ("Pan, region", LayoutKind.Schematic, (map, time) => Pan(map, time, 8)),
        ("Pan, close", LayoutKind.Schematic, (map, time) => Pan(map, time, 30)),
        ("Zoom, whole map to close and back", LayoutKind.Schematic, Zoom),
        ("Zoom, geographic", LayoutKind.Geographic, Zoom),
        ("Switch layout, four times a second", LayoutKind.Schematic, (map, time) => map.SwitchTo((int)(time * 4) % 2 == 0 ? LayoutKind.Schematic : LayoutKind.Geographic)),
    ];

    private static float s_fit;
    private static bool s_live, s_overlays;

    /// <param name="live">Adds 60 reports and as many kills, characters and a danger zone, a route and jump bridges, some of which change four times a second, and
    /// every value on the map, which change every second.</param>
    /// <param name="overlays">Adds a region and the systems near Jita in separate windows, which show the same intel.</param>
    public static int Run(bool live, bool overlays = false)
    {
        (s_live, s_overlays) = (live, overlays);
        return Start();
    }

    private static int Start() => AppBuilder.Configure<SpeedApp>().UsePlatformDetect().StartWithClassicDesktopLifetime([]);

    private static void Pan(MapNavigator map, double time, float zoom)
    {
        if (Math.Abs((map.Camera.Scale / (s_fit * zoom)) - 1) > 0.01)
        {
            Jump(map, s_fit * zoom / map.Camera.Scale);
        }

        map.PanBy((float)Math.Sin(time * 3) * 6, (float)Math.Cos(time * 3) * 6);
    }

    private static void Zoom(MapNavigator map, double time) =>
        Jump(map, s_fit * MathF.Pow(40, 0.5f - (0.5f * MathF.Cos((float)(time / Seconds * Math.Tau)))) / map.Camera.Scale);

    // Goes to the new scale at once, but is drawn like a frame in motion.
    private static void Jump(MapNavigator map, float factor)
    {
        map.ZoomBy(factor, new SKPoint(map.View.Width / 2, map.View.Height / 2));
        map.Advance(TimeSpan.Zero);
        map.Advance(TimeSpan.FromSeconds(1));
    }

    private sealed class SpeedApp : Application
    {
        private LiveMarks[] _marks = [];
        private MapValues[] _mapValues = [];
        private MapNavigator[] _overlays = [];

        public override void Initialize() => Styles.Add(new FluentTheme());

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            {
                return;
            }

            var data = ShippedMapData.Load();
            if (s_live)
            {
                var marks = LiveSample.Around(data, LiveSample.Jita, 60);
                _mapValues = [LiveSample.ValuesOf(data, ValueKind.Sovereignty), LiveSample.ValuesOf(data, ValueKind.Sovereignty, 1)];
                _marks = [marks, marks with { Hostiles = [.. marks.Hostiles.Skip(1)] }];
            }

            var navigator = new MapNavigator(new MapGeometrySet(new MapScene(data), new MapText(NameLanguage.English, 1), new MapOptions()));
            navigator.Travel = s_live ? LiveSample.Travel(data, LiveSample.Jita, 60) : TravelMarks.None;
            var control = new MapControl { Navigator = navigator };
            var window = new Window { Width = 1600, Height = 900, Title = "SMTx map check", Content = control };
            desktop.MainWindow = window;
            if (s_overlays)
            {
                var jita = data[LiveSample.Jita];
                _overlays = [Overlay(MapExtract.OfRegion(data, jita.Region), 0), Overlay(MapExtract.InRows(data, new JumpMap(data).Within(jita.Id, 5), 1), 1)];
            }

            window.Opened += (_, _) => Start(window, control, navigator, () => desktop.Shutdown());
        }

        private static MapNavigator Overlay(MapData data, int number)
        {
            var navigator = new MapNavigator(new MapGeometrySet(new MapScene(data), new MapText(NameLanguage.English, 1), new MapOptions()));
            new Window
            {
                Width = 400,
                Height = 400,
                Position = new PixelPoint(100 + (number * 700), 100),
                WindowStartupLocation = WindowStartupLocation.Manual,
                WindowDecorations = WindowDecorations.None,
                Background = null,
                TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                Content = new MapControl { Navigator = navigator, IsSeeThrough = true, Opacity = 0.9 },
            }.Show();
            return navigator;
        }

        private void Start(Window window, MapControl control, MapNavigator navigator, Action finished)
        {
            var clock = Stopwatch.StartNew();
            var gate = new Lock();
            var frames = new List<(long At, FrameTimes Times)>();
            string graphics = "?";
            int current = -1;
            control.FrameDrawn += (times, gpu) =>
            {
                lock (gate)
                {
                    frames.Add((Stopwatch.GetTimestamp(), times));
                    graphics = gpu?.Backend.ToString() ?? "none, drawn by the processor";
                }
            };
            Console.WriteLine($"System: {RuntimeInformation.OSDescription}, {Environment.ProcessorCount} threads, .NET {Environment.Version}");
            Console.WriteLine("| Case | Frames/s | Slowest 5% of frames | Rebuilding, usual / slowest 5% / longest | Drawing, usual / slowest 5% | Preparing, longest |");
            Console.WriteLine("|---|---|---|---|---|---|");
            Next();
            window.RequestAnimationFrame(Tick);

            void Next()
            {
                current++;
                navigator.SwitchTo(Cases[current].Layout);
                navigator.ShowAll(animate: false);
                s_fit = navigator.Camera.Scale;
                clock.Restart();
                lock (gate)
                {
                    frames.Clear();
                }
            }

            void Tick(TimeSpan _)
            {
                double time = clock.Elapsed.TotalSeconds;
                if (time > Seconds + 0.5)
                {
                    Print();
                    if (current == Cases.Length - 1)
                    {
                        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                            $"Drawn with {graphics}, {window.ClientSize.Width * window.RenderScaling:0} x {window.ClientSize.Height * window.RenderScaling:0} pixels."));
                        finished();
                        return;
                    }

                    Next();
                    time = 0;
                }

                if (_marks.Length > 0)
                {
                    navigator.Live = _marks[(int)(time * 4) % 2];
                    navigator.MapValues = _mapValues[(int)time % 2];
                    foreach (var overlay in _overlays)
                    {
                        overlay.Live = navigator.Live;
                    }
                }

                Cases[current].Move(navigator, time);
                control.InvalidateVisual();
                window.RequestAnimationFrame(Tick);
            }

            void Print()
            {
                (long At, FrameTimes Times)[] all;
                lock (gate)
                {
                    // The first frames after a change of case do not belong to the new case.
                    all = [.. frames.Skip(10)];
                }

                double[] gaps = [.. all.Zip(all.Skip(1), (a, b) => Stopwatch.GetElapsedTime(a.At, b.At).TotalMilliseconds).Order()];
                double[] rebuild = [.. all.Select(f => f.Times.Rebuild).Order()];
                double[] draw = [.. all.Select(f => f.Times.Draw).Order()];
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {Cases[current].Name} | {1000 / gaps.Average():0} | {At(gaps, 0.95):0.0} ms | {At(rebuild, 0.5):0.00} / {At(rebuild, 0.95):0.00} / {rebuild[^1]:0.00} ms | {At(draw, 0.5):0.00} / {At(draw, 0.95):0.00} ms | {all.Max(f => f.Times.Prepare):0.0} ms |"));
            }

            static double At(double[] sorted, double part) => sorted[(int)((sorted.Length - 1) * part)];
        }
    }
}
