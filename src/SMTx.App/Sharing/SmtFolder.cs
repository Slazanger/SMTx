using System.Collections.Immutable;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Core.Scans;
using SMTx.Core.Sovereignty;

namespace SMTx.App.Sharing;

/// <summary>
/// The contents of SMT's folder. Its character file is never opened, because it holds the sign-ins: the player signs in again here.
/// </summary>
/// <param name="Config">The preferences, under SMT's own names. Only those that are in the file.</param>
/// <param name="Colours">The same for the colours, as "#RRGGBB".</param>
/// <param name="AlertTexts">Reports containing one of these make a sound.</param>
/// <param name="Unknown">Names of systems that do not exist.</param>
/// <param name="Problems">Files that could not be read, and why.</param>
public sealed record SmtFolder(
    ImmutableDictionary<string, string> Config,
    ImmutableDictionary<string, string> Colours,
    ImmutableArray<string>? Channels,
    ImmutableArray<string>? ClearWords,
    ImmutableArray<string>? Ignored,
    ImmutableArray<string>? AlertTexts,
    ImmutableArray<BridgeEnd> Bridges,
    ImmutableArray<SystemId> Beacons,
    ImmutableDictionary<SystemId, ImmutableArray<HubUpgrade>> Hubs,
    ImmutableDictionary<SystemId, ImmutableArray<Signature>> Signatures,
    ImmutableArray<string> Unknown,
    ImmutableArray<string> Problems)
{
    // Far more than SMT ever writes.
    private const long MostBytes = 20_000_000;

    // SMT ignores this unless the player removes it from the list. Here it is recognised as a question.
    private const string NotIgnored = "Status";

    public bool? Flag(string name) => Config.GetValueOrDefault(name) is { } text && bool.TryParse(text, out bool value) ? value : null;

    public double? Number(string name) => Config.GetValueOrDefault(name) is { } text && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) ? value : null;

    /// <summary>Reads everything. Slow enough that it should not run on the UI thread. A missing or corrupt file does not stop the others from being read.</summary>
    public static SmtFolder Read(string folder, SystemNames names, CancellationToken cancel)
    {
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        var problems = ImmutableArray.CreateBuilder<string>();

        var config = Xml("MapConfig_05.dat");
        var plain = (config?.Elements() ?? []).Where(element => !element.HasElements).DistinctBy(element => element.Name.LocalName).ToImmutableDictionary(element => element.Name.LocalName, element => element.Value.Trim());
        var colours = (config?.Element("ActiveColourScheme")?.Elements() ?? []).Where(element => element.HasElements).DistinctBy(element => element.Name.LocalName)
            .Select(element => (element.Name.LocalName, Colour: ColourOf(element))).Where(colour => colour.Colour is not null).ToImmutableDictionary(colour => colour.LocalName, colour => colour.Colour!);

        var bridges = ImmutableArray.CreateBuilder<BridgeEnd>();
        foreach (var bridge in Xml("JumpBridges_01.dat")?.Elements("JumpBridge") ?? [])
        {
            if (System(bridge.Element("From")?.Value) is { } from && System(bridge.Element("To")?.Value) is { } to && from != to)
            {
                bridges.Add(new(from, to, Structure(bridge.Element("FromID"))));
                bridges.Add(new(to, from, Structure(bridge.Element("ToID"))));
            }
        }

        cancel.ThrowIfCancellationRequested();
        var hubs = HubText.Read(Text("InfrastructureUpgrades.txt") ?? "", names);
        unknown.UnionWith(hubs.Unknown);
        return new(
            plain, colours, Lines("IntelChannels.txt"), Lines("IntelClearFilters.txt"), Lines("IntelIgnoreFilters.txt")?.RemoveAll(word => word.Equals(NotIgnored, StringComparison.OrdinalIgnoreCase)), Lines("IntelAlertFilters.txt"), bridges.ToImmutable(),
            [.. (Lines("CynoBeacons.txt") ?? []).Select(System).OfType<SystemId>().Distinct()],
            hubs.Systems.Where(system => !system.Value.IsEmpty).ToImmutableDictionary(), Signatures(), [.. unknown], problems.ToImmutable());

        SystemId? System(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var found = names.Find(name);
            if (found is null)
            {
                unknown.Add(name.Trim());
            }

            return found;
        }

        ImmutableArray<string>? Lines(string name) => Text(name)?.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToImmutableArray();

        // SMT keeps them in a separate folder for each of its versions. The newest one is used.
        ImmutableDictionary<SystemId, ImmutableArray<Signature>> Signatures()
        {
            string? newest = null;
            try
            {
                newest = Directory.EnumerateFiles(folder, "Anoms.dat", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true }).MaxBy(File.GetLastWriteTimeUtc);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                problems.Add($"Anoms.dat: {error.Message}");
            }

            var systems = ImmutableDictionary.CreateBuilder<SystemId, ImmutableArray<Signature>>();
            foreach (var item in newest is null ? [] : Xml(Path.GetRelativePath(folder, newest))?.Element("Systems")?.Elements("item") ?? [])
            {
                var found = item.Element("value")?.Descendants("Anom").Select(anom => (Id: Value(anom, "Signature"), Type: SignatureText.TypeOf(Value(anom, "Type")), Name: Value(anom, "Name"), Time: Time(Value(anom, "TimeFound"))))
                    .Where(anom => anom.Id.Length is > 0 and <= 10 && anom.Time is not null).DistinctBy(anom => anom.Id).Select(anom => new Signature(anom.Id, anom.Type, anom.Name, anom.Time!.Value, anom.Time.Value)).ToImmutableArray() ?? [];
                if (!found.IsEmpty && System(item.Element("key")?.Value) is { } system)
                {
                    systems[system] = found;
                }
            }

            return systems.ToImmutable();
        }

        XElement? Xml(string name) => Load(name, stream =>
        {
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return XDocument.Load(reader).Root;
        });

        string? Text(string name) => Load(name, stream =>
        {
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });

        // SMT writes a copy first, in case it is interrupted.
        T? Load<T>(string name, Func<Stream, T?> read)
            where T : class
        {
            cancel.ThrowIfCancellationRequested();
            string? problem = null;
            foreach (string path in new[] { Path.Combine(folder, name), Path.Combine(folder, name + ".bak") }.Where(File.Exists))
            {
                try
                {
                    using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    return file.Length > MostBytes ? throw new IOException(Resources.Strings.FileTooBig) : read(file);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException)
                {
                    problem ??= $"{name}: {error.Message}";
                }
            }

            if (problem is not null)
            {
                problems.Add(problem);
            }

            return null;
        }
    }

    private static string Value(XElement element, string name) => element.Element(name)?.Value.Trim() ?? "";

    private static DateTimeOffset? Time(string text) => DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var time) ? time : null;

    private static long? Structure(XElement? element) => long.TryParse(element?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0 ? id : null;

    private static string? ColourOf(XElement element) =>
        byte.TryParse(element.Element("R")?.Value, CultureInfo.InvariantCulture, out byte red) && byte.TryParse(element.Element("G")?.Value, CultureInfo.InvariantCulture, out byte green)
            && byte.TryParse(element.Element("B")?.Value, CultureInfo.InvariantCulture, out byte blue) ? string.Create(CultureInfo.InvariantCulture, $"#{red:X2}{green:X2}{blue:X2}") : null;
}
