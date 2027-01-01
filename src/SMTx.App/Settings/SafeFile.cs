namespace SMTx.App.Settings;

/// <summary>Writes files so that a crash never leaves half of one.</summary>
public static class SafeFile
{
    /// <summary>Writes a second file beside it, which then takes its place. Makes the folder if there is none.</summary>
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
