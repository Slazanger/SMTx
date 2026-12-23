using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.OpenGL;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;

namespace MapSpeed;

public sealed record Case(string Name, Refresh Refresh, bool Zoom, int Copies = 1, bool Empty = false);

/// <summary>Draws the map in motion, one case after another, then shows a table of the results.</summary>
public sealed class SpeedTest : Panel
{
    private static readonly Case[] Cases =
    [
        new("Nothing drawn (the best this machine can show)", Refresh.Never, Zoom: false, Empty: true),
        new("Pan", Refresh.Never, Zoom: false),
        new("Zoom, never refreshed", Refresh.Never, Zoom: true),
        new("Zoom, refreshed in steps", Refresh.InSteps, Zoom: true),
        new("Zoom, refreshed every frame", Refresh.EveryFrame, Zoom: true),
        new("Same, ten times the map", Refresh.EveryFrame, Zoom: true, Copies: 10),
    ];

    private const double WarmUp = 0.7, Counting = 4, Cost = 1; // seconds
    private const double Cycle = 4;                           // seconds from the whole map to 40x and back
    private readonly View _view = new();
    private readonly StringBuilder _rows = new();
    private readonly Stopwatch _clock = new();
    private int _case = -1;

    public SpeedTest()
    {
        Background = Brushes.Black;
        Children.Add(_view);
    }

    public event Action<string>? Finished;

    public void Start()
    {
        Next();
        Tick(default);
    }

    private void Next()
    {
        _case++;
        float scaling = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        _view.Begin(Cases[_case], new MapMesh(new MapData(Cases[_case].Copies), scaling));
        _clock.Restart();
    }

    private void Tick(TimeSpan _)
    {
        double time = _clock.Elapsed.TotalSeconds;
        _view.Phase = time < WarmUp ? Phase.WarmUp : time < WarmUp + Counting ? Phase.Frames : Phase.Cost;
        if (time > WarmUp + Counting + Cost)
        {
            _rows.AppendLine(_view.Result());
            if (_case == Cases.Length - 1)
            {
                Finish();
                return;
            }

            Next();
            time = 0;
        }

        _view.Move(time, Cycle);
        TopLevel.GetTopLevel(this)!.RequestAnimationFrame(Tick);
    }

    private void Finish()
    {
        var top = TopLevel.GetTopLevel(this)!;
        string text = string.Create(CultureInfo.InvariantCulture, $"""
            System:   {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture}), .NET {Environment.Version}
            Graphics: {_view.Graphics}
            Drawing:  {top.ClientSize.Width * top.RenderScaling:0} x {top.ClientSize.Height * top.RenderScaling:0} pixels, every name shown

            | Case | Frames/s | Slowest 5% of frames | Longest | Work per frame | Of which rebuilding |
            |---|---|---|---|---|---|
            {_rows}
            """);
        Children.Clear();
        Children.Add(new TextBox { Text = text, IsReadOnly = true, FontFamily = "Consolas,Menlo,monospace", AcceptsReturn = true });
        Finished?.Invoke(text);
    }

    private enum Phase { WarmUp, Frames, Cost }

    private sealed class View : Control
    {
        private readonly object _lock = new();
        private readonly List<double> _frames = [], _work = [], _build = [];
        private Case _case = Cases[0];
        private MapMesh _mesh = null!;
        private SKRect _bounds;
        private SKMatrix _camera;
        private long _last;

        public Phase Phase { get; set; }
        public string Graphics { get; private set; } = "?";

        public void Begin(Case next, MapMesh mesh)
        {
            lock (_lock)
            {
                (_case, _mesh, _bounds, _last) = (next, mesh, new MapData().Bounds, 0);
                _frames.Clear();
                _work.Clear();
                _build.Clear();
            }
        }

        public void Move(double time, double cycle)
        {
            double scaling = TopLevel.GetTopLevel(this)!.RenderScaling, w = Bounds.Width * scaling, h = Bounds.Height * scaling;
            double fit = Math.Min(w / _bounds.Width, h / _bounds.Height);
            double turn = 0.5 - 0.5 * Math.Cos(time / cycle * Math.Tau);
            double zoom = _case.Zoom ? fit * Math.Pow(40, turn) : fit;
            double drift = _case.Zoom ? 0 : 60;
            _camera = SKMatrix.CreateScaleTranslation((float)zoom, (float)zoom,
                (float)(w / 2 + drift * Math.Sin(time * 3)), (float)(h / 2 + drift * Math.Cos(time * 3)));
            InvalidateVisual();
        }

        public string Result()
        {
            lock (_lock)
            {
                var frames = _frames.Order().ToList();
                var work = _work.Order().ToList();
                var build = _build.Order().ToList();
                if (frames.Count == 0 || work.Count == 0)
                {
                    return $"| {_case.Name} | no frames were drawn | | | | |";
                }

                // The rebuild column is the slowest 5%, because "in steps" rebuilds on few frames.
                return string.Create(CultureInfo.InvariantCulture,
                    $"| {_case.Name} | {1000 / frames.Average():0} | {At(frames, 0.95):0.0} ms | {frames[^1]:0.0} ms | {At(work, 0.5):0.0} ms, slowest 5% {At(work, 0.95):0.0} ms | {At(build, 0.95):0.0} ms |");
            }

            static double At(List<double> sorted, double part) => sorted[(int)((sorted.Count - 1) * part)];
        }

        public override void Render(DrawingContext context) =>
            context.Custom(new Operation(this, _mesh, _case, _camera, Phase, new Rect(Bounds.Size)));

        private void Record(MapMesh mesh, Phase phase, long start, double build)
        {
            long now = Stopwatch.GetTimestamp();
            lock (_lock)
            {
                if (mesh != _mesh)
                {
                    return; // a late frame of the case before
                }

                if (phase == Phase.Frames)
                {
                    if (_last != 0)
                    {
                        _frames.Add(Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds);
                    }

                    _last = now;
                }
                else if (phase == Phase.Cost)
                {
                    _work.Add(Stopwatch.GetElapsedTime(start, now).TotalMilliseconds);
                    _build.Add(build);
                }
            }
        }

        private sealed class Operation(View owner, MapMesh mesh, Case test, SKMatrix camera, Phase phase, Rect bounds) : ICustomDrawOperation
        {
            public Rect Bounds => bounds;
            public void Dispose() { }
            public bool HitTest(Point p) => false;
            public bool Equals(ICustomDrawOperation? other) => false;

            public void Render(ImmediateDrawingContext context)
            {
                using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()!.Lease();
                long start = Stopwatch.GetTimestamp();
                lease.SkCanvas.Save();
                lease.SkCanvas.SetMatrix(SKMatrix.Identity); // the camera already works in real pixels
                if (!test.Empty)
                {
                    mesh.Draw(lease.SkCanvas, lease.GrContext, camera, test.Refresh);
                }

                lease.SkCanvas.Restore();
                if (phase == Phase.Cost)
                {
                    // Waits for the GPU, so that the time covers all the work. Not done while counting frames.
                    lease.SkSurface?.Flush();
                    lease.GrContext?.Flush(true, true);
                }

                owner.Record(mesh, phase, start, mesh.LastBuildMs);
                if (owner.Graphics == "?")
                {
                    owner.Graphics = Describe(lease);
                }
            }

            private static string Describe(ISkiaSharpApiLease lease)
            {
                if (lease.GrContext is null)
                {
                    return "none, drawn by the processor";
                }

                try
                {
                    using var api = lease.TryLeasePlatformGraphicsApi();
                    return (api?.Context as IGlContext)?.GlInterface.Renderer ?? lease.GrContext.Backend.ToString();
                }
                catch (Exception error)
                {
                    return $"{lease.GrContext.Backend} (name not available: {error.GetType().Name})";
                }
            }
        }
    }
}
