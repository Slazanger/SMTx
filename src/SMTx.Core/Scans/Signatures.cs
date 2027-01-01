using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace SMTx.Core.Scans;

/// <summary>What a cosmic signature turned out to be. These names are saved, so never rename one.</summary>
public enum SignatureKind
{
    Unknown,
    Wormhole,
    Relic,
    Data,
    Gas,
    Ore,
    Combat,
}

/// <summary>A signature as copied from the game's probe scanner.</summary>
/// <param name="Id">Such as "ABC-123".</param>
/// <param name="Type">In the game's language. Empty until the signature has been scanned far enough.</param>
/// <param name="Name">The same.</param>
public sealed record SignatureLine(string Id, string Type, string Name);

/// <summary>A signature that the player found in a system.</summary>
/// <param name="Found">When it was first pasted.</param>
/// <param name="Seen">When it was last pasted.</param>
public sealed record Signature(string Id, string Type, string Name, DateTimeOffset Found, DateTimeOffset Seen)
{
    public SignatureKind Kind => SignatureText.KindOf(Type);
}

/// <summary>The player's scan results for one system.</summary>
/// <param name="Pasted">When a list was last pasted.</param>
/// <param name="Signatures">Sorted by ID.</param>
public sealed record SystemSignatures(DateTimeOffset Pasted, ImmutableArray<Signature> Signatures)
{
    public static SystemSignatures Empty { get; } = new(DateTimeOffset.MinValue, []);

    /// <summary>
    /// The signature was not in the last list, so it is probably gone. The game leaves out anything hidden by its filters, so only the player can know.
    /// </summary>
    public bool IsGone(Signature signature) => signature.Seen < Pasted;

    /// <summary>
    /// Adds new signatures, and fills in details that are now known. A known type or name is kept if the list has none, such as after probes were lost.
    /// </summary>
    public SystemSignatures With(IEnumerable<SignatureLine> lines, DateTimeOffset now)
    {
        var all = Signatures.ToDictionary(signature => signature.Id);
        foreach (var line in lines)
        {
            var before = all.GetValueOrDefault(line.Id);
            all[line.Id] = new Signature(line.Id, line.Type.Length > 0 ? line.Type : before?.Type ?? "", line.Name.Length > 0 ? line.Name : before?.Name ?? "", before?.Found ?? now, now);
        }

        return new(now, [.. all.Values.OrderBy(signature => signature.Id, StringComparer.Ordinal)]);
    }

    public SystemSignatures WithoutGone() => this with { Signatures = [.. Signatures.Where(signature => !IsGone(signature))] };

    public SystemSignatures Without(string id) => this with { Signatures = [.. Signatures.Where(signature => signature.Id != id)] };
}

/// <summary>Reads and writes probe scanner lists: ID, group, type, name, strength and distance, separated by tabs.</summary>
public static partial class SignatureText
{
    private const string EnglishGroup = "Cosmic Signature";

    // In all of the game's languages, from CCP. A line without one of these is a signature, so that nothing is lost if a translation changes.
    private static readonly string[] AnomalyGroups =
        ["Cosmic Anomaly", "Kosmische Anomalie", "Anomalía cósmica", "Anomalie cosmique", "宇宙の特異点", "코즈믹 어노말리", "Космическая аномалия", "异常空间"];

    // Parts of the words in the eight languages. The export has no such list, and only the English words are certain. The text itself is always shown as well.
    private static readonly (SignatureKind Kind, string[] Words)[] Kinds =
    [
        (SignatureKind.Wormhole, ["wormhole", "wurmloch", "agujero de gusano", "trou de ver", "ワームホール", "웜홀", "червоточин", "虫洞"]),
        (SignatureKind.Relic, ["relic", "relikt", "reliqu", "reliquia", "遺物", "유물", "реликт", "археолог", "遗迹"]),
        (SignatureKind.Data, ["data", "daten", "datos", "données", "データ", "데이터", "данны", "数据"]),
        (SignatureKind.Gas, ["gas", "gaz", "ガス", "가스", "газ", "气"]),
        (SignatureKind.Ore, ["ore ", "erz", "mineral", "minerai", "鉱石", "광석", "руд", "矿"]),
        (SignatureKind.Combat, ["combat", "kampf", "戦闘", "전투", "боев", "战斗"]),
    ];

    /// <param name="anomalies">The number of cosmic anomalies left out. Everybody can see those without probes.</param>
    public static ImmutableArray<SignatureLine> Read(string text, out int anomalies)
    {
        var lines = new List<SignatureLine>();
        anomalies = 0;
        foreach (string line in text.Split('\n'))
        {
            string[] cells = [.. line.Split('\t').Select(cell => cell.Trim())];
            if (cells.Length < 4 || !Id().IsMatch(cells[0]))
            {
                continue;
            }

            if (AnomalyGroups.Contains(cells[1], StringComparer.OrdinalIgnoreCase))
            {
                anomalies++;
            }
            else
            {
                lines.Add(new(cells[0], TypeOf(cells[2]), cells[3]));
            }
        }

        return [.. lines.DistinctBy(line => line.Id)];
    }

    /// <summary>SMT writes a word for a type that is not known yet, where the game leaves it empty.</summary>
    public static string TypeOf(string text) => text.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ? "" : text;

    /// <summary>In the game's format, so that others can paste it, including into SMT.</summary>
    public static string Write(IEnumerable<Signature> signatures) => string.Join('\n', signatures.Select(signature => $"{signature.Id}\t{EnglishGroup}\t{signature.Type}\t{signature.Name}\t\t"));

    public static SignatureKind KindOf(string type)
    {
        string text = type + " ";
        return type.Length == 0 ? SignatureKind.Unknown : Kinds.FirstOrDefault(kind => kind.Words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase))).Kind;
    }

    [GeneratedRegex("^[A-Z]{3}-[0-9]{3}$")]
    private static partial Regex Id();
}
