using System.Globalization;

namespace SMTx.Build;

/// <summary>Builds the Android package: a single file that is installed on a phone.</summary>
internal static class AndroidPackage
{
    public const string Project = "src/SMTx.Android/SMTx.Android.csproj";

    /// <summary>Phones and tablets. The only Android package in a release.</summary>
    public const string Phones = "android-arm64";

    /// <summary>Phones and tablets, and emulators on a computer.</summary>
    public static readonly string[] Systems = [Phones, "android-x64"];

    public const string Keys = "SMTX_SIGN_ANDROID_KEYSTORE";

    private const string Alias = "SMTX_SIGN_ANDROID_ALIAS", Password = "SMTX_SIGN_ANDROID_PASSWORD";

    /// <summary>Added to the name of a package that is not signed with our key. Android refuses packages without any signature, so it is signed with the key of the
    /// computer that built it.</summary>
    public const string TestKeySuffix = "-test-key";

    public static string NameOf(string rid, string version, bool signed) => $"SMTx-{version}-{rid}{(signed ? "" : TestKeySuffix)}.apk";

    /// <summary>The number Android uses to tell which of two packages is newer. Test versions have the same number as the release they lead to, which can be installed
    /// over them.</summary>
    public static int NumberOf(string version)
    {
        if (!Packages.IsRelease(version))
        {
            return 1;
        }

        int[] parts = [.. version.Split('-')[0].Split('.').Select(part => int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture))];
        return parts is [< 2000, < 1000, < 1000] ? (parts[0] * 1_000_000) + (parts[1] * 1_000) + parts[2] : throw new BuildException($"Android cannot count to version {version}.");
    }

    /// <summary>The build arguments for signing with our key. The password is only referred to by name, never shown. Empty if there is no key, in which case a release
    /// is refused: anyone who installs a release signed with another key can never get an update.</summary>
    /// <param name="read">Reads an environment variable. Empty is the same as missing.</param>
    public static string[] SigningArguments(string version, Func<string, string?> read)
    {
        string[] missing = [.. new[] { Keys, Alias, Password }.Where(name => string.IsNullOrWhiteSpace(read(name)))];
        return missing.Length switch
        {
            3 when Packages.IsRelease(version) => throw new BuildException($"A release for Android has to be signed with our key. docs/releasing.md says how to set {AndroidKeys.Secret} or {Keys}, {Alias} and {Password}."),
            3 => [],
            0 => ["-p:AndroidKeyStore=true", $"-p:AndroidSigningKeyStore={Path.GetFullPath(read(Keys)!)}", $"-p:AndroidSigningKeyAlias={read(Alias)}", $"-p:AndroidSigningStorePass=env:{Password}", $"-p:AndroidSigningKeyPass=env:{Password}"],
            _ => throw new BuildException($"To sign for Android, this is missing: {string.Join(", ", missing)}."),
        };
    }
}
