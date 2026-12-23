using SkiaSharp;

namespace MapSpeed;

/// <summary>
/// An invented map the size of EVE's: 5,202 systems in 70 clusters, joined by 6,874 gates. Always the same, so
/// results from different machines can be compared.
/// </summary>
public sealed class MapData
{
    public const int SystemCount = 5202;
    public const int GateCount = 6874;
    private const int Clusters = 70;

    public SKPoint[] Systems { get; }
    public int[] Security { get; }
    public string[] Names { get; }
    public (int A, int B)[] Gates { get; }
    public SKRect Bounds { get; }

    /// <param name="copies">Lays this many maps almost on top of each other, to find the limit.</param>
    public MapData(int copies = 1)
    {
        var random = new Random(8500);
        var systems = new SKPoint[SystemCount];
        for (int i = 0; i < SystemCount; i++)
        {
            int cluster = i % Clusters;
            double angle = cluster * 2.399963, distance = 420 * Math.Sqrt((cluster + 0.5) / Clusters);
            double a = random.NextDouble() * Math.Tau, r = 62 * Math.Sqrt(random.NextDouble());
            systems[i] = new((float)(distance * Math.Cos(angle) + r * Math.Cos(a)), (float)(distance * Math.Sin(angle) + r * Math.Sin(a)));
        }

        var gates = JoinNeighbours(systems);
        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        char Letter() => letters[random.Next(letters.Length)];
        var names = Enumerable.Range(0, SystemCount).Select(_ => $"{Letter()}{Letter()}{Letter()}-{Letter()}{Letter()}").ToArray();
        var security = Enumerable.Range(0, SystemCount).Select(_ => random.Next(3)).ToArray();

        var offsets = Enumerable.Range(0, copies).Select(i => new SKPoint(i * 7.3f, i * 5.1f)).ToArray();
        Systems = [.. offsets.SelectMany(o => systems.Select(s => s + o))];
        Names = [.. offsets.SelectMany(_ => names)];
        Security = [.. offsets.SelectMany(_ => security)];
        Gates = [.. Enumerable.Range(0, copies).SelectMany(c => gates.Select(g => (g.A + c * SystemCount, g.B + c * SystemCount)))];
        Bounds = new(Systems.Min(s => s.X), Systems.Min(s => s.Y), Systems.Max(s => s.X), Systems.Max(s => s.Y));
    }

    // Joins everything it can with short gates, then adds the next shortest ones up to the real number.
    private static (int A, int B)[] JoinNeighbours(SKPoint[] systems)
    {
        var candidates = new List<(int A, int B, float Length)>();
        for (int a = 0; a < systems.Length; a++)
        {
            candidates.AddRange(Enumerable.Range(0, systems.Length).Where(b => b != a)
                .Select(b => (A: a, B: b, Length: SKPoint.DistanceSquared(systems[a], systems[b])))
                .Where(c => c.Length < 900).OrderBy(c => c.Length).Take(8).Where(c => c.A < c.B));
        }

        candidates.Sort((x, y) => x.Length.CompareTo(y.Length));
        int[] group = [.. Enumerable.Range(0, systems.Length)];
        int Root(int i) => group[i] == i ? i : group[i] = Root(group[i]);
        var chosen = new List<(int, int)>();
        var spare = new List<(int, int)>();
        foreach (var (a, b, _) in candidates)
        {
            int ra = Root(a), rb = Root(b);
            (ra == rb ? spare : chosen).Add((a, b));
            group[ra] = rb;
        }

        return [.. chosen.Concat(spare).Take(GateCount)];
    }
}
