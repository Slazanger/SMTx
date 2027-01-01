namespace SMTx.Build;

/// <summary>Writes the Android key store from a GitHub secret to a file for the duration of a build. On a developer's computer it is already a file, and none of
/// this is needed.</summary>
internal sealed class AndroidKeys : IDisposable
{
    public const string Secret = "SMTX_ANDROID_KEYS";

    private readonly string _folder;

    private AndroidKeys(string folder) => _folder = folder;

    private string File => Path.Combine(_folder, "smtx.p12");

    /// <summary>Null if there is no key store.</summary>
    /// <param name="read">Reads an environment variable. Empty is the same as missing, because that is what GitHub returns for a secret that does not exist.</param>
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

    /// <summary>Adds the location of the key store to the environment variables.</summary>
    public Func<string, string?> Over(Func<string, string?> read) => name => name == AndroidPackage.Keys ? File : read(name);

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
