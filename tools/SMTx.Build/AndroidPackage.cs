using System.Globalization;

namespace SMTx.Build;

/// <summary>Makes the package for Android: one file that a phone installs.</summary>
internal static class AndroidPackage
{
    public const string Project = "src/SMTx.Android/SMTx.Android.csproj";

    /// <summary>Phones and tablets. The only one in a release.</summary>
    public const string Phones = "android-arm64";

    /// <summary>Phones and tablets, and emulators on a computer.</summary>
    public static readonly string[] Systems = [Phones, "android-x64"];

    public const string Keys = "SMTX_SIGN_ANDROID_KEYSTORE";

    private const string Alias = "SMTX_SIGN_ANDROID_ALIAS", Password = "SMTX_SIGN_ANDROID_PASSWORD";

    /// <summary>Added to the name of a package that is not signed with our key. Android refuses one without any signature, so it has that of the computer it was made on.</summary>
    public const string TestKeySuffix = "-test-key";

    public static string NameOf(string rid, string version, bool signed) => $"SMTx-{version}-{rid}{(signed ? "" : TestKeySuffix)}.apk";

    /// <summary>The number by which Android tells the newer of two packages. Versions for testing have the same as the one they lead to, which can be installed over them.</summary>
    public static int NumberOf(string version)
    {
        if (!Packages.IsRelease(version))
        {
            return 1;
        }

        int[] parts = [.. version.Split('-')[0].Split('.').Select(part => int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture))];
        return parts is [< 2000, < 1000, < 1000] ? (parts[0] * 1_000_000) + (parts[1] * 1_000) + parts[2] : throw new BuildException($"Android cannot count to version {version}.");
    }

    /// <summary>What tells the build to sign with our key. The password is only named here, never shown. Empty if there is no key, which a release is refused without:
    /// who installs one with another key can never get an update.</summary>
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
