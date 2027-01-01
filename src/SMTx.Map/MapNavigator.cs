using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>Where one map view is looking and what is picked in it. Knows nothing about windows or pointers.</summary>
public sealed class MapNavigator
{
    private const float ZoomSeconds = 0.14f, TravelSeconds = 0.3f, Margin = 48;

    private MapGeometrySet _geometries;
    private MapCamera _from, _target;
    private float _duration;
    private TimeSpan? _started;
    private Action? _waiting;

    /// <param name="camera">Where to look first. Null shows everything.</param>
    public MapNavigator(MapGeometrySet geometries, LayoutKind layout = LayoutKind.Schematic, MapCamera? camera = null)
    {
        _geometries = geometries;
        WholeLayout = layout;
        Camera = _target = camera ?? new MapCamera(default, 1);
        IsPlaced = camera is not null;
    }

    /// <summary>Something that is drawn has changed.</summary>
    public event Action? Changed;

    public event Action? SelectionChanged;

    public event Action? FollowingChanged;

    public MapScene Scene => _geometries.Scene;

    /// <summary>A region on its own is always schematic.</summary>
    public LayoutKind LayoutKind => Scene.Part.IsWhole ? WholeLayout : LayoutKind.Schematic;

    /// <summary>The layout that the player chose for the whole map. It is kept while the map shows one region.</summary>
    public LayoutKind WholeLayout { get; private set; }

    public MapGeometry Geometry => _geometries[LayoutKind];

    public MapCamera Camera { get; private set; }

    public SKSize View { get; private set; }

    /// <summary>False until the map knows how large it is and where to look.</summary>
    public bool IsPlaced { get; private set; }

    public bool Moving => _duration > 0;

    public DetailLevel Level => DetailLevels.At(Geometry.Layout, Camera.Scale);

    public SystemId? Selected { get; private set; }

    public int SelectedIndex => Selected is { } id ? Scene.IndexOf(id) : -1;

    public int HoveredIndex { get; private set; } = -1;

    /// <summary>Reports, characters and danger zone. Shared by all maps.</summary>
    public LiveMarks Live
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Changed?.Invoke();
            }
        }
    }
        = LiveMarks.None;

    /// <summary>The route and everything else about travelling. Shared by all maps.</summary>
    public TravelMarks Travel
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Changed?.Invoke();
            }
        }
    }
        = TravelMarks.None;

    /// <summary>What this map says about its systems.</summary>
    public LensView Lens
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Changed?.Invoke();
            }
        }
    }
        = LensView.Security;

    /// <summary>The map moves along with a character. It stops when the player looks somewhere else.</summary>
    public bool IsFollowing
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                FollowingChanged?.Invoke();
            }
        }
    }

    private float SmallestScale => Math.Min(FitScale(Geometry.Layout.Bounds), DetailLevels.StartOf(DetailLevel.WideRegion, Geometry.Layout)) * 0.7f;

    // Far enough to pull the closest pairs apart in the geographic layout.
    private float LargestScale => DetailLevels.StartOf(DetailLevel.Close, Geometry.Layout) * (LayoutKind == LayoutKind.Schematic ? 2.5f : 12);

    /// <summary>
    /// Changes to another part of the map or to the whole of it, or to another text size, language or set of options. The camera stays where it is, because a part
    /// has the places of the whole map. Only between a region and the geographic layout there is nothing in common, so say what to show next.
    /// </summary>
    public void Open(MapGeometrySet geometries)
    {
        _geometries = geometries;
        HoveredIndex = -1;
        Changed?.Invoke();
    }

    public void Resize(SKSize view)
    {
        View = view;
        if (view is { Width: > 0, Height: > 0 } && _waiting is { } show)
        {
            _waiting = null;
            show();
        }
        else if (view is { Width: > 0, Height: > 0 } && !IsPlaced)
        {
            Show(Geometry.Layout.Bounds, animate: false);
        }

        Changed?.Invoke();
    }

    public void PanBy(float x, float y)
    {
        Stop();
        IsFollowing = false;
        var bounds = Geometry.Layout.Bounds;
        Camera = _target = Camera with
        {
            Centre = new(
                Math.Clamp(Camera.Centre.X - (x / Camera.Scale), bounds.Left, bounds.Right),
                Math.Clamp(Camera.Centre.Y - (y / Camera.Scale), bounds.Top, bounds.Bottom)),
        };
        Changed?.Invoke();
    }

    public void ZoomBy(float factor, SKPoint around)
    {
        // Turning the wheel again during the animation adds to where it was going.
        float scale = Math.Clamp(_target.Scale * factor, SmallestScale, LargestScale);
        GoTo(Camera.ZoomedAround(around, scale, View), ZoomSeconds);
    }

    /// <summary>Zooms at once, because the map has to stay under the fingers.</summary>
    public void PinchBy(float factor, SKPoint around)
    {
        Stop();
        Camera = _target = Camera.ZoomedAround(around, Math.Clamp(Camera.Scale * factor, SmallestScale, LargestScale), View);
        Changed?.Invoke();
    }

    public void ShowAll(bool animate = true)
    {
        IsFollowing = false;
        Show(Geometry.Layout.Bounds, animate);
    }

    /// <summary>Shows everything without ending <see cref="IsFollowing"/>, for when the character that is followed leads to another part of the map.</summary>
    public void ShowAllAndFollow() => Show(Geometry.Layout.Bounds, animate: false);

    /// <summary>Selects a system and shows it from far away, with a good part of the map around it.</summary>
    public void ShowFromAfar(SystemId system)
    {
        int index = Scene.IndexOf(system);
        if (index < 0)
        {
            return;
        }

        Select(system);
        IsFollowing = false;
        if (!WaitForSize(() => ShowFromAfar(system)))
        {
            GoTo(new MapCamera(Geometry.Layout.Points[index], FitScale(Geometry.Layout.Bounds) * 3), TravelSeconds);
        }
    }

    /// <summary>The region in the middle of the view. Null while the map is too far away to be about one, and when the map is about one region or warzone anyway.</summary>
    public RegionId? RegionInView => Scene.Part.IsWhole && Level >= DetailLevel.Region && IsPlaced ? Scene.Systems[Geometry.Layout.Nearest(Camera.Centre)].Region : null;

    public void ShowRegion(RegionId region, bool animate = true) => ShowSystems(system => system.Region == region, animate);

    public void ShowConstellation(ConstellationId constellation, bool animate = true) => ShowSystems(system => system.Constellation == constellation, animate);

    /// <summary>Shows some systems as large as they fit.</summary>
    public void ShowSystems(IReadOnlySet<SystemId> systems, bool animate = true) => ShowSystems(system => systems.Contains(system.Id), animate);

    private void ShowSystems(Func<SolarSystem, bool> included, bool animate)
    {
        var points = new List<SKPoint>();
        for (int i = 0; i < Scene.Systems.Length; i++)
        {
            if (included(Scene.Systems[i]))
            {
                points.Add(Geometry.Layout.Points[i]);
            }
        }

        if (points.Count > 0)
        {
            IsFollowing = false;
            Show(MapLayout.BoundsOf(points), animate);
        }
    }

    /// <summary>Selects a system and brings it to the middle, close enough to read the names around it.</summary>
    public void ShowSystem(SystemId system)
    {
        int index = Scene.IndexOf(system);
        if (index < 0)
        {
            return;
        }

        Select(system);
        IsFollowing = false;
        if (WaitForSize(() => ShowSystem(system)))
        {
            return;
        }

        float readable = Math.Max(DetailLevels.StartOf(DetailLevel.Region, Geometry.Layout) * 1.6f, Geometry.ValuesFrom);
        GoTo(new MapCamera(Geometry.Layout.Points[index], Math.Clamp(Math.Max(Camera.Scale, readable), SmallestScale, LargestScale)), TravelSeconds);
    }

    /// <summary>
    /// Brings a system to the middle without selecting it, and without coming closer unless names cannot be read. A map of one region or warzone keeps still while the system
    /// can be seen.
    /// </summary>
    public void Follow(SystemId system)
    {
        int index = Scene.IndexOf(system);
        if (index >= 0 && !Scene.Part.IsWhole && IsPlaced && View is { Width: > 0, Height: > 0 } && IsInView(Geometry.Layout.Points[index]))
        {
            return;
        }

        if (index >= 0 && !WaitForSize(() => Follow(system)))
        {
            float readable = Math.Max(DetailLevels.StartOf(DetailLevel.Region, Geometry.Layout) * 1.2f, Geometry.ValuesFrom);
            GoTo(new MapCamera(Geometry.Layout.Points[index], Math.Clamp(Math.Max(_target.Scale, readable), SmallestScale, LargestScale)), TravelSeconds);
        }
    }

    /// <summary>The system that an exit label under a pixel leads to, or null.</summary>
    public SystemId? ExitAt(SKPoint pixel)
    {
        int exit = Geometry.HitTestExit(pixel, Camera, View);
        return exit < 0 ? null : Scene.Systems[Geometry.Exits[exit].To].Id;
    }

    /// <summary>Changes the layout around the selected system, or the one nearest the middle, which stays where it is on screen. Not for a region or warzone on its own.</summary>
    public void SwitchTo(LayoutKind kind)
    {
        if (kind == LayoutKind || !Scene.Part.IsWhole)
        {
            return;
        }

        Stop();
        var before = Geometry.Layout;
        bool whole = Camera.Scale <= FitScale(before.Bounds) * 1.05f;
        int anchor = SelectedIndex;
        if (anchor < 0 || !IsInView(before.Points[anchor]))
        {
            anchor = before.Nearest(Camera.Centre);
        }

        var pixel = Camera.ToView(before.Points[anchor], View);
        WholeLayout = kind;
        HoveredIndex = -1;
        if (whole)
        {
            Show(Geometry.Layout.Bounds, animate: false);
            return;
        }

        var after = Geometry.Layout;
        float scale = Math.Clamp(Camera.Scale * before.Spacing / after.Spacing, SmallestScale, LargestScale);
        var place = after.Points[anchor];
        Camera = _target = new MapCamera(new(place.X - ((pixel.X - (View.Width / 2)) / scale), place.Y - ((pixel.Y - (View.Height / 2)) / scale)), scale);
        Changed?.Invoke();
    }

    /// <summary>A system is somewhere in the view now.</summary>
    public bool Shows(SystemId system) => IsPlaced && View is { Width: > 0, Height: > 0 } && Scene.IndexOf(system) is >= 0 and var index && IsInView(Geometry.Layout.Points[index]);

    /// <summary>Something will lie over the lower part of the view. Moves the selected system up if it would be hidden.</summary>
    /// <param name="free">How much of the height stays free, from the top.</param>
    public void Uncover(float free)
    {
        if (SelectedIndex is >= 0 and var index && IsPlaced && IsInView(Geometry.Layout.Points[index])
            && Camera.ToView(Geometry.Layout.Points[index], View).Y is var y && y > free - Margin)
        {
            bool following = IsFollowing;
            PanBy(0, (free / 2) - y);
            IsFollowing = following;
        }
    }

    public int SystemAt(SKPoint pixel) => Geometry.HitTest(pixel, Camera, View);

    /// <summary>The player does not want anything to glide: the map is there at once.</summary>
    public bool IsStill { get; set; }

    public void Select(SystemId? system)
    {
        if (system != Selected)
        {
            Selected = system;
            SelectionChanged?.Invoke();
            Changed?.Invoke();
        }
    }

    public void Hover(int index)
    {
        if (index != HoveredIndex)
        {
            HoveredIndex = index;
            Changed?.Invoke();
        }
    }

    /// <summary>Moves an animation on to a point in time. Call it once per frame while <see cref="Moving"/>.</summary>
    public void Advance(TimeSpan now)
    {
        if (!Moving)
        {
            return;
        }

        _started ??= now;
        float part = Math.Clamp((float)(now - _started.Value).TotalSeconds / _duration, 0, 1);
        Camera = MapCamera.Between(_from, _target, 1 - ((1 - part) * (1 - part)));
        if (part >= 1)
        {
            Stop();
        }

        Changed?.Invoke();
    }

    /// <param name="phase">How far running dots are along their lines, from 0 to 1.</param>
    public MapFrame CreateFrame(MapTheme theme, float pixelScale, float phase = 0) =>
        new(_geometries, LayoutKind, theme, Camera, pixelScale, Moving, SelectedIndex, HoveredIndex) { Live = Live, Lens = Lens, Travel = Travel, Phase = phase };

    /// <summary>Looks where it did at another time, at once.</summary>
    /// <param name="camera">Null shows everything.</param>
    public void Return(LayoutKind layout, MapCamera? camera)
    {
        Stop();
        (WholeLayout, HoveredIndex, _waiting) = (layout, -1, null);
        if (camera is { } place)
        {
            (Camera, _target, IsPlaced) = (place, place, true);
            Changed?.Invoke();
        }
        else
        {
            Show(Geometry.Layout.Bounds, animate: false);
        }
    }

    /// <summary>A map in a panel that has never been shown has no size yet. What it was asked to show then waits.</summary>
    private bool WaitForSize(Action show)
    {
        if (View is { Width: > 0, Height: > 0 })
        {
            IsPlaced = true;
            return false;
        }

        _waiting = show;
        return true;
    }

    private void Show(SKRect area, bool animate)
    {
        if (WaitForSize(() => Show(area, animate: false)))
        {
            return;
        }

        var camera = new MapCamera(new(area.MidX, area.MidY), Math.Clamp(ReadableScale(FitScale(area)), SmallestScale, LargestScale / 2));
        if (animate)
        {
            GoTo(camera, TravelSeconds);
        }
        else
        {
            Stop();
            Camera = _target = camera;
            Changed?.Invoke();
        }
    }

    private void GoTo(MapCamera target, float seconds)
    {
        if (IsStill)
        {
            Stop();
            Camera = _target = target;
            Changed?.Invoke();
            return;
        }

        (_from, _target, _duration, _started) = (Camera, target, seconds, null);
        Changed?.Invoke();
    }

    private void Stop() => (_duration, _started) = (0, null);

    private float FitScale(SKRect area) =>
        Math.Min(Math.Max(View.Width - (2 * Margin), 50) / Math.Max(area.Width, 1), Math.Max(View.Height - (2 * Margin), 50) / Math.Max(area.Height, 1));

    /// <summary>A region on its own that only just misses the scale where values begin is shown with them, and its edges a little closer to those of the view.</summary>
    private float ReadableScale(float scale) =>
        !Scene.Part.IsWhole && Geometry.ValuesFrom is var values && scale < values && scale > values * 0.85f ? values : scale;

    private bool IsInView(SKPoint place)
    {
        var pixel = Camera.ToView(place, View);
        return pixel.X >= 0 && pixel.Y >= 0 && pixel.X <= View.Width && pixel.Y <= View.Height;
    }
}
