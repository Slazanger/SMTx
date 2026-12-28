namespace SMTx.Build;

/// <summary>Writes the key store for Android from a GitHub secret into a file for as long as a build runs. On a developer's computer it is a file already, and none of this is needed.</summary>
internal sealed class AndroidKeys : IDisposable
{
    public const string Secret = "SMTX_ANDROID_KEYS";

    private readonly string _folder;

    private AndroidKeys(string folder) => _folder = folder;

    private string File => Path.Combine(_folder, "smtx.p12");

    /// <summary>Null if there is none.</summary>
    /// <param name="read">Reads an environment variable. Empty is the same as missing, because that is what GitHub gives for a secret that does not exist.</param>
    public static AndroidKeys? Install(Func<string, string?> read)
    {
        if (string.IsNullOrWhiteSpace(read(Secret)))
        {
            return null;
        }

        byte[] keys;
        try
        {
            keys = Convert.FromBase64String(read(Secret)!);
        }
        catch (FormatException)
        {
            throw new BuildException($"{Secret} has to be a file in Base64.");
        }

        var installed = new AndroidKeys(Directory.CreateTempSubdirectory("smtx-signing-").FullName);
        System.IO.File.WriteAllBytes(installed.File, keys);
        return installed;
    }

    /// <summary>Adds where the key store is to what the environment says.</summary>
    public Func<string, string?> Over(Func<string, string?> read) => name => name == AndroidPackage.Keys ? File : read(name);

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
