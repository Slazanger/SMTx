using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>A mark that is shown between two scales. The box is in pixels around the mark's place on the map.</summary>
public readonly record struct Mark(SKRect Box, float From, float Until)
{
    public bool IsShownAt(float scale) => scale >= From && scale < Until;
}

/// <summary>An area's name and its position in the layout.</summary>
/// <param name="Constellation">Null for a region.</param>
public readonly record struct AreaName(string Text, SKPoint Place, Mark Mark, ConstellationId? Constellation = null);

/// <summary>
/// A label at a system whose gate leads far across the map to another region. It says where the gate goes, so that nobody has
/// to follow the line.
/// </summary>
/// <param name="From">The system that the label belongs to.</param>
/// <param name="Direction">The direction of the arrow, in eighths of a turn clockwise from the right.</param>
/// <param name="ShortText">Shown beside the pill: the region.</param>
/// <param name="LongText">Shown beside the card: the system and the region.</param>
public readonly record struct RegionExit(int From, int To, int Direction, string ShortText, Mark Short, string LongText, Mark Long);

/// <summary>
/// How a system looks at each scale in one layout: a dot, then a pill (a circle, or a square if it has stations) containing its value, then a card, with its name beside
/// it. Drawing and hit testing both use these boxes.
/// </summary>
public sealed class MapGeometry
{
    public const float DotRadius = 4;
    public const int MaxIcons = 3;

    /// <summary>The space for the arrow at the start of an exit label. The arrow is drawn as a shape, because not every system font has arrows.</summary>
    public const float ExitArrow = 12;

    /// <summary>Above this number of hostiles, the badge only says that there are more.</summary>
    public const int LargestCount = 99;

    internal const float Gap = 2;

    /// <summary>The corner radius for systems with stations.</summary>
    internal const float SquareCorner = 2;

    internal const float PinSize = 21, SignSize = 11, CampSize = 13;
    private const float FarGate = 4, IconSize = 10;

    // How much later than the first systems they may all still change together. Enough for EVE's grid. Any more, and the map of Domain on its own opens without values.
    private const float Soon = 1.1f;

    private readonly List<int> _near = [];

    public MapGeometry(MapScene scene, LayoutKind kind, MapText text, MapOptions options)
    {
        Scene = scene;
        Layout = scene[kind];
        Text = text;
        Options = options;

        float region = DetailLevels.StartOf(DetailLevel.Region, Layout), close = DetailLevels.StartOf(DetailLevel.Close, Layout);
        float value = MathF.Ceiling(text.Measure("-0.0", TextStyle.Value).Width);
        // The same with every font. Any larger, and neighbours in crowded regions such as Domain would have no room for their values and stay dots.
        PillSize = new SKSize(20 * text.Size, 20 * text.Size);
        BadgeSize = new SKSize(MathF.Ceiling(text.Measure($"{LargestCount}", TextStyle.Value).Width) + 6, text.LineHeight(TextStyle.Value) + 1);
        CardBar = value + 9;
        CardSize = new SKSize(CardBar + (92 * text.Size), text.LineHeight(TextStyle.SystemName) + text.LineHeight(TextStyle.CardDetail) + 12);
        var pill = Centred(PillSize);
        var card = Centred(CardSize);
        var dot = new SKRect(-DotRadius, -DotRadius, DotRadius, DotRadius);
        var reach = new SKSize(190 * text.Size, 60 * text.Size);

        int count = scene.Systems.Length;
        Dots = new Mark[count];
        Pills = new Mark[count];
        Cards = new Mark[count];
        Names = new Mark[count];
        Icons = FindIcons();

        // Trade hubs and systems with more gates keep their marks when there is not enough room for all.
        var hubs = scene.Data.PointsOfInterest.Where(p => p.Kind == PointOfInterestKind.MarketHub).Select(p => scene.IndexOf(p.System)).ToHashSet();
        int[] order = [.. Enumerable.Range(0, count)
            .OrderByDescending(hubs.Contains).ThenByDescending(i => scene.GateCounts[i]).ThenBy(i => scene.Systems[i].Id.Value)];

        // Pills and cards only avoid each other. Everything beside a system avoids the systems as well.
        var pills = new Declutter(Layout, region, reach);
        var cards = new Declutter(Layout, close, reach);
        var beside = new Declutter(Layout, region, reach);
        var badges = new Declutter(Layout, region, reach);
        float[] pillsFrom = new float[count], cardsFrom = new float[count];
        foreach (int i in order)
        {
            pillsFrom[i] = pills.Place(i, pill).From;
            cardsFrom[i] = cards.Place(i, card).From;
            beside.Add(i, RoomOf(i, pill), 0);

            // Always kept free, so that nothing moves when a report comes in.
            cards.Add(i, BadgeBox(i, card), cardsFrom[i]);
        }

        // A few dots among the values would look as if they meant something.
        float larger = Math.Max(text.Size, 1) * Soon;
        ValuesFrom = ChangeTogether(pillsFrom, region * larger);
        ChangeTogether(cardsFrom, close * larger);
        for (int i = 0; i < count; i++)
        {
            float pillFrom = Math.Min(pillsFrom[i], cardsFrom[i]);
            Cards[i] = new Mark(card, cardsFrom[i], float.PositiveInfinity);
            Pills[i] = new Mark(pill, pillFrom, cardsFrom[i]);
            Dots[i] = new Mark(dot, 0, pillFrom);
        }

        foreach (int i in order)
        {
            // Away from where a neighbour's hostiles would appear, but not at the cost of losing the name altogether.
            var name = beside.Place(i, NamePlaces(i, RoomOf(i, pill)));
            Names[i] = new Mark(name.Box, Math.Min(name.From, Cards[i].From), Cards[i].From);
        }

        foreach (int i in order)
        {
            badges.Add(i, BadgeBox(i, pill), 0);
            badges.Add(i, KillBox(i, pill), 0);
        }

        // Then move names away from where a neighbour's hostiles would appear, if that costs no name anything. Being visible comes first.
        foreach (int i in order)
        {
            if (!badges.IsFree(i, Names[i].Box) && Names[i].From < Cards[i].From)
            {
                var name = beside.Move(i, Names[i].Box, NamePlaces(i, RoomOf(i, pill)), box => badges.IsFree(i, box));
                Names[i] = new Mark(name.Box, name.From, Cards[i].From);
            }
        }

        Exits = FindExits(beside, cards, pill, card);

        var constellations = scene.Data.Constellations.Where(c => !scene.Data[c.Region].Hidden).ToList();
        var numbers = constellations.Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i);
        ConstellationOf = [.. scene.Systems.Select(s => numbers[s.Constellation])];
        if (scene.Warzone is { } warzone && kind == LayoutKind.Schematic)
        {
            // The blank spaces between these areas are intentional.
            (Areas, Gaps) = (WarzoneAreas.Find(scene, warzone), []);
            AreaPieces = [.. Areas.Select(area => AreaGaps.Triangles(area, 0.005f * Layout.Spacing * Layout.Spacing))];
        }
        else
        {
            Areas = kind == LayoutKind.Schematic ? SystemAreas.Find(Layout) : [];
            Gaps = AreaGaps.Find(Layout, Areas);
            AreaPieces = [.. Areas.Select(area => new[] { area })];
        }

        Borders = ConstellationBorders.Find(Areas, ConstellationOf);
        int[] own = [.. Enumerable.Range(0, count).Where(i => !scene.IsOutside(i))];
        if (!scene.Part.IsWhole)
        {
            // Only some systems of the neighbouring constellations are on the map, so their borders and names would be misleading.
            var known = own.Select(i => scene.Systems[i].Constellation).ToHashSet();
            var inside = constellations.Select(c => known.Contains(c.Id)).ToArray();
            Borders = [.. Borders.Where(piece => inside[piece.Own] || (piece.Other >= 0 && inside[piece.Other]))];
            constellations.RemoveAll(c => !known.Contains(c.Id));
        }

        var inConstellation = own.ToLookup(i => scene.Systems[i].Constellation);
        var inRegion = own.ToLookup(i => scene.Systems[i].Region);
        var language = text.Language;
        LocalConstellationNames = LocalNames(beside, constellations.Where(c => c.Name.English.Length > 0).Select(c => (c.Name.In(language), inConstellation[c.Id].ToArray())), close);

        // Leaves room for a total after each name.
        float total = text.Measure("99.9k", TextStyle.Value).Width + 5;
        ConstellationNames = AreaNames(constellations.Where(c => c.Name.English.Length > 0).Select(c => (c.Name.In(language), (ConstellationId?)c.Id, inConstellation[c.Id].ToArray())), TextStyle.ConstellationName,
            DetailLevels.StartOf(DetailLevel.WideRegion, Layout), region, total);
        RegionNames = AreaNames(scene.Data.Regions.Where(r => !r.Hidden && inRegion.Contains(r.Id) && r.Name.English.Length > 0).Select(r => (r.Name.In(language), (ConstellationId?)null, inRegion[r.Id].ToArray())), TextStyle.RegionName,
            0.2f / Layout.Spacing, DetailLevels.StartOf(DetailLevel.WideRegion, Layout) * RegionNamesUntil, 0);
    }

    /// <summary>Where <see cref="RegionNames"/> end and <see cref="RegionTitles"/> begin, relative to where constellation names begin.</summary>
    internal const float RegionNamesUntil = 1.25f;

    public MapScene Scene { get; }

    public MapLayout Layout { get; }

    public MapText Text { get; }

    public MapOptions Options { get; }

    public SKSize PillSize { get; }

    /// <summary>The scale from which systems show their values, except for systems that do not have room yet.</summary>
    public float ValuesFrom { get; }

    /// <summary>The box of a value in the middle of a pill. Smaller than the text if the text would extend past the edge of the circle, as with wide fonts.</summary>
    public SKRect ValueBox(SKSize text)
    {
        const float Edge = 1.2f;

        // Digits fill about 60% of the line height.
        float x = text.Width / 2, y = text.Height * 0.3f;
        float part = Math.Min(1, ((PillSize.Width / 2) - Edge) / MathF.Sqrt((x * x) + (y * y)));
        return Centred(new SKSize(text.Width * part, text.Height * part));
    }

    /// <summary>How far a name's box may extend over a pill. Text does not fill the height of its box, so the two do not touch.</summary>
    internal float NameSlack => 3 * Text.Size;

    /// <summary>The size of the badge that shows the number of hostiles.</summary>
    public SKSize BadgeSize { get; }

    public SKSize CardSize { get; }

    /// <summary>The width of the coloured bar on the left of a card.</summary>
    public float CardBar { get; }

    public Mark[] Dots { get; }

    public Mark[] Pills { get; }

    public Mark[] Cards { get; }

    public Mark[] Names { get; }

    /// <summary>Each system's markers, most informative first.</summary>
    public MarkerIcon[][] Icons { get; }

    public RegionExit[] Exits { get; }

    public AreaName[] RegionNames { get; }

    /// <summary>Constellation names on their own, before system names appear.</summary>
    public AreaName[] ConstellationNames { get; }

    /// <summary>Constellation names between the systems, where there is room.</summary>
    public AreaName[] LocalConstellationNames { get; }

    /// <summary>Each system's constellation, as a number, as used in <see cref="Borders"/>.</summary>
    public int[] ConstellationOf { get; }

    /// <summary>
    /// The area around each system, for a background without gaps. Empty in the geographic layout, where systems at other heights would cut the areas to pieces.
    /// </summary>
    public AreaCorner[][] Areas { get; }

    /// <summary>The convex pieces to fill for each of the <see cref="Areas"/>.</summary>
    public AreaCorner[][][] AreaPieces { get; }

    /// <summary>The blank spaces that are surrounded by areas.</summary>
    public AreaGap[] Gaps { get; }

    /// <summary>The corner radius of a card for a system without stations.</summary>
    public float CardCorner => CardSize.Height * 0.42f;

    /// <summary>Where a system's name goes on its card. Smaller if the name would cross the edge or a round corner, as the longest names do with wide fonts.</summary>
    public SKRect CardNameBox(int system, SKSize text)
    {
        // The tops of the letters are about a quarter of a line below the top of the line.
        var card = Cards[system].Box;
        float corner = Scene.Systems[system].NpcStations > 0 ? SquareCorner : CardCorner;
        float left = card.Left + CardBar + 6, top = card.Top + 5, up = Math.Max(corner - 5 - (text.Height / 4), 0);
        float room = card.Right - corner + MathF.Sqrt((corner * corner) - (up * up)) - 1 - left;
        float fit = Math.Min(room / text.Width, 1);
        return SKRect.Create(left, top + (text.Height * (1 - fit) / 2), text.Width * fit, text.Height * fit);
    }

    /// <summary>Empty in the geographic layout, where constellation areas overlap.</summary>
    public BorderPiece[] Borders { get; }

    /// <summary>The size of dots at a scale: small on the whole map, and full size once there is room.</summary>
    public float DotGrowth(float scale) => Math.Clamp(scale * Layout.Spacing / 16, 0.35f, 1);

    /// <summary>Whether a gate's line crosses so much of the map that a label says more than the line does.</summary>
    public bool IsFar(in SceneGate gate) =>
        Layout.Kind == LayoutKind.Schematic && Scene.Part.IsWhole && gate.Kind is GateKind.BetweenRegions or GateKind.Jove
        && SKPoint.Distance(Layout.Points[gate.A], Layout.Points[gate.B]) > FarGate * Layout.Spacing;

    /// <summary>The text below the name of a system beyond the region or warzone that the map is about.</summary>
    public string RegionOf(int system) => $"({Scene.Data[Scene.Systems[system].Region].Name.In(Text.Language)})";

    /// <summary>The box of one icon on the bottom edge of a body.</summary>
    public SKRect IconBox(SKRect body, int index, int shown)
    {
        float size = IconSize * Text.Size;
        return SKRect.Create(body.MidX - (shown * size / 2) + (index * size), body.Bottom - (size * 0.3f), size, size);
    }

    /// <summary>Where hostiles are shown: on a body's top right corner, or on its right side if the system's name is above it.</summary>
    public SKRect BadgeBox(int system, SKRect body)
    {
        float over = Math.Min(body.Width / 4, 4), down = Math.Min(body.Height / 4, 3);
        return SKRect.Create(body.Right - over, SideOfName(system, body) == NameSide.Above ? -BadgeSize.Height / 2 : body.Top - BadgeSize.Height + down, BadgeSize.Width, BadgeSize.Height);
    }

    /// <summary>Where kills are shown: on a body's top left corner, or on its bottom left corner if the system's name is above it.</summary>
    public SKRect KillBox(int system, SKRect body)
    {
        float over = Math.Min(body.Width / 4, 4), down = Math.Min(body.Height / 4, 3);
        return SKRect.Create(body.Left + over - BadgeSize.Width, SideOfName(system, body) == NameSide.Above ? body.Bottom - down : body.Top - BadgeSize.Height + down, BadgeSize.Width, BadgeSize.Height);
    }

    /// <summary>Where a gang's size is shown: on a body's bottom left corner, or on its left side if the system's name is above or below it.</summary>
    /// <param name="signs">How many wormholes and beacons are already shown on the left side.</param>
    public SKRect GangBox(int system, SKRect body, int signs = 0)
    {
        var kills = KillBox(system, body);
        var side = SideOfName(system, body);
        if (side is not (NameSide.Above or NameSide.Below))
        {
            return kills with { Top = body.Bottom - 3, Bottom = body.Bottom - 3 + BadgeSize.Height };
        }

        float right = signs == 0 ? kills.Right : SignBox(system, body, signs - 1).Left;
        return SKRect.Create(right - BadgeSize.Width, side == NameSide.Above ? kills.Top - BadgeSize.Height : kills.Bottom, BadgeSize.Width, BadgeSize.Height);
    }

    /// <summary>Where the player's own flag is shown: on a body's bottom right corner, below the space for hostiles and clear of the system's name.</summary>
    /// <param name="place">Further marks, for homes and clones, go to the right of the flag.</param>
    public SKRect FlagBox(int system, SKRect body, int place = 0)
    {
        float size = (body.Width <= DotRadius * 2 ? 9 : 12) * Text.Size;
        float top = body.Bottom - (size / 2);
        top = SideOfName(system, body) switch
        {
            NameSide.Below => Math.Min(top, Names[system].Box.Top - size),
            NameSide.Right => Math.Max(top, Names[system].Box.Bottom),
            NameSide.Left => Math.Max(top, SignBox(system, body, 0).Bottom),
            _ => top,
        };
        return SKRect.Create(body.Right - 3 + (size * place), Math.Max(top, BadgeBox(system, body).Bottom), size, size);
    }

    /// <summary>Where a stop's number is shown: in a pin above the middle of a body, or above the system's own name if the name is there.</summary>
    public SKRect PinBox(int system, SKRect body)
    {
        float size = PinSize * Text.Size;
        bool nameAbove = SideOfName(system, body) == NameSide.Above && body.Width > DotRadius * 2;
        return SKRect.Create(body.MidX - (size / 2), (nameAbove ? Names[system].Box.Top : body.Top) - size + 1, size, size);
    }

    /// <summary>Where a wormhole or beacon is shown: to the left of a body's middle, or to the right if the system's name is on the left.</summary>
    public SKRect SignBox(int system, SKRect body, int place)
    {
        float size = SignSize * Text.Size;
        float left = SideOfName(system, body) == NameSide.Left ? body.Right - 2 + (size * place) : body.Left + 2 - (size * (place + 1));
        return SKRect.Create(left, body.MidY - (size / 2), size, size);
    }

    /// <summary>
    /// Where a gatecamp is shown: on the edge of a body, towards the gate. If the system's name or icons are in the way, it moves along the line to
    /// the gate until it is past them, as soon as that is still in the nearer half of the line. Any further out, it would seem to be at the other end.
    /// </summary>
    /// <param name="body">The body, with the scales at which it is shown.</param>
    public IEnumerable<Mark> CampBoxes(int system, Mark body, SKPoint toGate)
    {
        float length = Math.Max(toGate.Length, 1e-6f), x = toGate.X / length, y = toGate.Y / length;
        float edge = Math.Min(
            Math.Abs(x) < 0.01f ? float.MaxValue : body.Box.Width / 2 / Math.Abs(x),
            Math.Abs(y) < 0.01f ? float.MaxValue : body.Box.Height / 2 / Math.Abs(y)) + (CampSize / 2);
        var name = SideOfName(system, body.Box) == NameSide.None ? SKRect.Empty : Names[system].Box;
        var icons = SKRect.Empty;
        if (Icons[system].Length > 0 && body.Box.Width > DotRadius * 2)
        {
            int shown = Math.Min(Icons[system].Length, MaxIcons);
            icons = SKRect.Union(IconBox(body.Box, 0, shown), IconBox(body.Box, shown - 1, shown));
        }

        float reach = edge;
        float furthest = edge + 300;
        while (reach < furthest && (At(reach).IntersectsWith(name) || At(reach).IntersectsWith(icons)))
        {
            reach++;
        }

        float clearFrom = reach > edge ? Math.Clamp(2 * reach / length, body.From, body.Until) : body.From;
        if (clearFrom > body.From)
        {
            yield return new Mark(At(edge), body.From, clearFrom);
        }

        if (clearFrom < body.Until)
        {
            yield return new Mark(At(reach), clearFrom, body.Until);
        }

        SKRect At(float distance) => SKRect.Create((x * distance) - (CampSize / 2), (y * distance) - (CampSize / 2), CampSize, CampSize);
    }

    /// <summary>
    /// Makes systems change at the same scale: when the last of them has room. Systems without room at <paramref name="latest"/> do not count and change later,
    /// each on its own.
    /// There are many of these in the geographic layout, where one close pair would hold back the whole map, and a few on maps of one region or warzone.
    /// </summary>
    /// <returns>The scale at which they change.</returns>
    private static float ChangeTogether(float[] from, float latest)
    {
        float together = from.Where(scale => scale <= latest).DefaultIfEmpty(latest).Max();
        for (int i = 0; i < from.Length; i++)
        {
            from[i] = Math.Max(from[i], together);
        }

        return together;
    }

    /// <summary>The boxes that represent a system, each with the scales at which it is used.</summary>
    public IEnumerable<Mark> Bodies(int system) => [Dots[system], Pills[system], Cards[system]];

    /// <summary>The box that represents the system itself at a scale.</summary>
    public SKRect BodyAt(int system, float scale)
    {
        if (Cards[system].IsShownAt(scale))
        {
            return Cards[system].Box;
        }

        if (Pills[system].IsShownAt(scale))
        {
            return Pills[system].Box;
        }

        float radius = DotRadius * DotGrowth(scale);
        return new SKRect(-radius, -radius, radius, radius);
    }

    /// <summary>The corner radius of the box that represents the system at a scale: that of a circle, that of a card, or square if the system has stations.</summary>
    public float CornerAt(int system, float scale) =>
        Scene.Systems[system].NpcStations > 0 ? SquareCorner : IsRoundAt(system, scale) ? BodyAt(system, scale).Width / 2 : CardCorner;

    /// <summary>Whether the box that represents the system at a scale is a circle: always, unless it has stations or is shown as a card.</summary>
    public bool IsRoundAt(int system, float scale) => Scene.Systems[system].NpcStations == 0 && !Cards[system].IsShownAt(scale);

    /// <summary>The system under a pixel, or -1. Allows a few pixels of leeway, because dots are small.</summary>
    public int HitTest(SKPoint pixel, MapCamera camera, SKSize view)
    {
        const float Slack = 5;
        var place = camera.ToMap(pixel, view);
        float x = 130 * Text.Size / camera.Scale, y = 50 * Text.Size / camera.Scale;
        _near.Clear();
        Layout.Find(new SKRect(place.X - x, place.Y - y, place.X + x, place.Y + y), _near);

        int best = -1;
        float distance = float.MaxValue;
        foreach (int i in _near)
        {
            var at = camera.ToView(Layout.Points[i], view);
            float dx = pixel.X - at.X, dy = pixel.Y - at.Y;
            var body = BodyAt(i, camera.Scale);
            body.Inflate(Slack, Slack);
            bool hit = body.Contains(dx, dy) || (Names[i].IsShownAt(camera.Scale) && Names[i].Box.Contains(dx, dy));
            float d = (dx * dx) + (dy * dy);
            if (hit && d < distance)
            {
                (best, distance) = (i, d);
            }
        }

        return best;
    }

    /// <summary>The exit label under a pixel, as an index into <see cref="Exits"/>, or -1.</summary>
    public int HitTestExit(SKPoint pixel, MapCamera camera, SKSize view)
    {
        for (int i = 0; i < Exits.Length; i++)
        {
            ref readonly var exit = ref Exits[i];
            var at = camera.ToView(Layout.Points[exit.From], view);
            float x = pixel.X - at.X, y = pixel.Y - at.Y;
            if ((exit.Short.IsShownAt(camera.Scale) && exit.Short.Box.Contains(x, y))
                || (exit.Long.IsShownAt(camera.Scale) && exit.Long.Box.Contains(x, y)))
            {
                return i;
            }
        }

        return -1;
    }

    private static SKRect Centred(SKSize size) => new(-size.Width / 2, -size.Height / 2, size.Width / 2, size.Height / 2);

    /// <summary>Which side of a body the system's name is on. A card has the name inside.</summary>
    private NameSide SideOfName(int system, SKRect body)
    {
        var name = Names[system].Box;
        return name.Height <= 0 || body.Height >= CardSize.Height ? NameSide.None
            : name.Bottom <= (-PillSize.Height / 2) + NameSlack ? NameSide.Above
            : name.Top >= (PillSize.Height / 2) - NameSlack ? NameSide.Below
            : name.Left > 0 ? NameSide.Right
            : NameSide.Left;
    }

    private SKRect WithIcons(int system, SKRect body) => Icons[system].Length == 0 ? body : body with { Bottom = IconBox(body, 0, 1).Bottom };

    /// <summary>The part of a pill that names avoid, including the icons below it.</summary>
    private SKRect RoomOf(int system, SKRect pill)
    {
        var room = WithIcons(system, pill);
        room.Top += NameSlack;
        room.Bottom -= Icons[system].Length == 0 ? NameSlack : 0;
        return room;
    }

    private SKRect WithBadge(int system, SKRect body)
    {
        var badge = BadgeBox(system, body);
        return body with { Top = Math.Min(body.Top, badge.Top), Right = badge.Right };
    }

    private MarkerIcon[][] FindIcons()
    {
        var points = Scene.Data.PointsOfInterest.ToLookup(p => p.System);
        return [.. Scene.Systems.Select(system =>
        {
            var icons = new List<MarkerIcon>();
            Add(SystemMarkers.PointsOfInterest, points[system.Id].Any(p => p.Kind == PointOfInterestKind.MarketHub), MarkerIcon.MarketHub);
            Add(SystemMarkers.PointsOfInterest, points[system.Id].Any(p => p.Kind != PointOfInterestKind.MarketHub), MarkerIcon.PointOfInterest);
            Add(SystemMarkers.PointsOfInterest, system.Features.HasFlag(SystemFeatures.JoveGate), MarkerIcon.JoveGate);
            Add(SystemMarkers.Invasion, system.Invasion == InvasionOutcome.TriglavianMinorVictory, MarkerIcon.Triglavian);
            Add(SystemMarkers.Invasion, system.Invasion is InvasionOutcome.EdencomFortress or InvasionOutcome.EdencomMinorVictory, MarkerIcon.Edencom);
            Add(SystemMarkers.JoveObservatories, system.Features.HasFlag(SystemFeatures.JoveObservatory), MarkerIcon.JoveObservatory);
            Add(SystemMarkers.BlueStars, system.Features.HasFlag(SystemFeatures.BlueStar), MarkerIcon.BlueStar);
            Add(SystemMarkers.IceBelts, system.Features.HasFlag(SystemFeatures.IceBelt), MarkerIcon.IceBelt);
            return icons.ToArray();

            void Add(SystemMarkers marker, bool present, MarkerIcon icon)
            {
                if (present && Options.Markers.HasFlag(marker))
                {
                    icons.Add(icon);
                }
            }
        })];
    }

    private RegionExit[] FindExits(Declutter beside, Declutter cards, SKRect pill, SKRect card)
    {
        var exits = new List<RegionExit>();
        foreach (var gate in Scene.Gates)
        {
            if (IsFar(gate))
            {
                Add(gate.A, gate.B);
                Add(gate.B, gate.A);
            }
        }

        return [.. exits];

        void Add(int from, int to)
        {
            var system = Scene.Systems[to];
            string region = Scene.Data[system.Region].Name.In(Text.Language);
            var direction = Layout.Points[to] - Layout.Points[from];
            string shortText = region, longText = $"{system.Name.In(Text.Language)} ({region})";
            float cardFrom = Cards[from].From;
            var near = beside.Place(from, ExitPlaces(WithBadge(from, WithIcons(from, pill)), ExitSize(shortText), direction));
            var far = cards.Place(from, ExitPlaces(WithBadge(from, WithIcons(from, card)), ExitSize(longText), direction));
            exits.Add(new RegionExit(
                from, to, ((int)MathF.Round(MathF.Atan2(direction.Y, direction.X) / (MathF.PI / 4)) + 8) % 8,
                shortText, new Mark(near.Box, Math.Min(near.From, cardFrom), cardFrom),
                longText, new Mark(far.Box, Math.Max(far.From, cardFrom), float.PositiveInfinity)));
        }
    }

    private SKSize ExitSize(string text)
    {
        var size = Text.Measure(text, TextStyle.CardDetail);
        return new SKSize(size.Width + 8 + ExitArrow, size.Height + 2);
    }

    /// <summary>Possible places for a label around a body, starting with the side that the gate leads to.</summary>
    private static SKRect[] ExitPlaces(SKRect body, SKSize size, SKPoint direction)
    {
        const float Space = 5;
        float w = size.Width, h = size.Height;
        float right = body.Right + Space, left = body.Left - Space - w, above = body.Top - Space - h, below = body.Bottom + Space;
        var places = new List<SKRect> { SKRect.Create(right, -h / 2, w, h), SKRect.Create(left, -h / 2, w, h) };
        foreach (float row in new[] { above, below, above - h, below + h })
        {
            places.Add(SKRect.Create(right, row, w, h));
            places.Add(SKRect.Create(left, row, w, h));
            places.Add(SKRect.Create(-w / 2, row, w, h));
        }

        return [.. places.OrderByDescending(box =>
        {
            // How well the place matches the direction, minus a penalty for being further away.
            float length = MathF.Sqrt((box.MidX * box.MidX) + (box.MidY * box.MidY));
            return (((box.MidX * direction.X) + (box.MidY * direction.Y)) / (length * direction.Length)) - (length / 400);
        })];
    }

    private SKRect[] NamePlaces(int system, SKRect body)
    {
        var size = Text.Measure(Scene.Systems[system].Name.In(Text.Language), TextStyle.SystemName);
        if (Scene.IsOutside(system))
        {
            var region = Text.Measure(RegionOf(system), TextStyle.CardDetail);
            size = new SKSize(Math.Max(size.Width, region.Width), size.Height + region.Height);
        }

        float half = size.Width / 2, below = body.Bottom, above = body.Top - size.Height;

        return
        [
            SKRect.Create(-half, below, size.Width, size.Height),
            SKRect.Create(-half, above, size.Width, size.Height),
            SKRect.Create(body.Right + Gap, -size.Height / 2, size.Width, size.Height),
            SKRect.Create(body.Left - Gap - size.Width, -size.Height / 2, size.Width, size.Height),
            SKRect.Create(body.Left, below, size.Width, size.Height),
            SKRect.Create(body.Right - size.Width, below, size.Width, size.Height),
            SKRect.Create(body.Left, above, size.Width, size.Height),
            SKRect.Create(body.Right - size.Width, above, size.Width, size.Height),
        ];
    }

    internal SKPoint Middle(int[] systems)
    {
        float x = 0, y = 0;
        foreach (int i in systems)
        {
            x += Layout.Points[i].X;
            y += Layout.Points[i].Y;
        }

        return new SKPoint(x / systems.Length, y / systems.Length);
    }

    /// <summary>Puts each name near the middle of its area, but between the systems and other marks.</summary>
    private AreaName[] LocalNames(Declutter beside, IEnumerable<(string Text, int[] Systems)> areas, float until)
    {
        var names = new List<AreaName>();
        foreach (var (text, systems) in areas)
        {
            var size = Text.Measure(text, TextStyle.CardDetail);
            var middle = Middle(systems);
            var candidates = systems
                .OrderBy(i => SKPoint.DistanceSquared(Layout.Points[i], middle))
                .SelectMany(i => new[] { 2, -2, 3, -3 }.Select(rows =>
                    (i, SKRect.Create(-size.Width / 2, (rows * PillSize.Height) - (size.Height / 2), size.Width, size.Height))))
                .ToArray();
            var placed = beside.Place(candidates);
            names.Add(new AreaName(text, Layout.Points[placed.System], new Mark(placed.Box, Math.Min(placed.From, until), until)));
        }

        return [.. names];
    }

    /// <summary>Puts each name in the middle of its area. The names only avoid each other.</summary>
    private AreaName[] AreaNames(IEnumerable<(string Text, ConstellationId? Constellation, int[] Systems)> areas, TextStyle style, float earliest, float until, float after)
    {
        var all = areas.OrderByDescending(area => area.Systems.Length).ToArray();
        var places = new MapLayout(Layout.Kind, [.. all.Select(area => Middle(area.Systems))]);
        var declutter = new Declutter(places, earliest, new SKSize(100 * Text.Size, 45 * Text.Size));
        return [.. all.Select((area, i) =>
        {
            var size = Text.Measure(area.Text, style);
            var placed = declutter.Place(i, [.. new[] { 0, -0.8f, 0.8f, -1.6f, 1.6f }.Select(lines =>
                SKRect.Create(-size.Width / 2, (size.Height * lines) - (size.Height / 2), size.Width + after, size.Height))]);
            return new AreaName(area.Text, places.Points[i], new Mark(placed.Box with { Right = placed.Box.Right - after }, placed.From, until), area.Constellation);
        })];
    }

    private enum NameSide
    {
        None,
        Above,
        Below,
        Left,
        Right,
    }
}
