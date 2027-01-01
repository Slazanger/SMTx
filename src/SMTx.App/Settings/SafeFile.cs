namespace SMTx.App.Settings;

/// <summary>Writes files so that a crash never leaves one half written.</summary>
public static class SafeFile
{
    /// <summary>Writes a second file beside the original, then replaces the original with it. Creates the folder if necessary.</summary>
    public static void Write(string path, Action<Stream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string next = path + ".new";
        using (var file = File.Create(next))
        {
            write(file);
        }

        File.Move(next, path, overwrite: true);
    }
}
