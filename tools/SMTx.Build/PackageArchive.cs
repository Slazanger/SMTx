using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace SMTx.Build;

/// <summary>Puts a published app into a zip (Windows) or tar.gz (Linux, macOS) holding one folder.</summary>
internal static class PackageArchive
{
    private const string AppExecutable = "SMTx.Desktop";

    private const UnixFileMode ReadableFile =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private const UnixFileMode ProgramFile =
        ReadableFile | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    public static string Create(string sourceFolder, string outputFolder, string name, string rid)
    {
        Directory.CreateDirectory(outputFolder);
        bool windows = rid.StartsWith("win-", StringComparison.Ordinal);
        string path = Path.Combine(outputFolder, name + (windows ? ".zip" : ".tar.gz"));
        File.Delete(path);

        var files = Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories)
            .Select(file => (Path: file, Entry: $"{name}/{Path.GetRelativePath(sourceFolder, file).Replace('\\', '/')}"))
            .OrderBy(file => file.Entry, StringComparer.Ordinal);

        if (windows)
        {
            using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
            foreach (var (file, entry) in files)
            {
                zip.CreateEntryFromFile(file, entry, CompressionLevel.Optimal);
            }
        }
        else
        {
            using var gzip = new GZipStream(File.Create(path), CompressionLevel.Optimal);
            using var tar = new TarWriter(gzip, TarEntryFormat.Pax);
            foreach (var (file, entry) in files)
            {
                using var content = File.OpenRead(file);
                tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, entry)
                {
                    DataStream = content,
                    ModificationTime = File.GetLastWriteTimeUtc(file),

                    // Set here because Windows has no such permission to copy, and the app would not start without it.
                    Mode = Path.GetFileName(file) is AppExecutable or "createdump" ? ProgramFile : ReadableFile,
                });
            }
        }

        return path;
    }

    /// <summary>Writes the SHA-256 in the form that <c>sha256sum --check</c> and <c>shasum -a 256 --check</c> read.</summary>
    public static string WriteChecksum(string package)
    {
        using var stream = File.OpenRead(package);
        string hash = Convert.ToHexStringLower(SHA256.HashData(stream));
        string path = package + ".sha256";
        File.WriteAllText(path, $"{hash}  {Path.GetFileName(package)}\n");
        return path;
    }
}
