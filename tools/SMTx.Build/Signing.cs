namespace SMTx.Build;

/// <summary>
/// How packages are signed. Everything comes from environment variables and is passed on to vpk in other variables, never on a command line, because the output of
/// a build can be public and some of the values may be passwords. docs/releasing.md says what to put in them.
/// </summary>
/// <param name="ForVpk">The variables that vpk reads.</param>
internal sealed record Signing(IReadOnlyDictionary<string, string> ForVpk)
{
    // Any one of these is enough.
    private static readonly (string Ours, string Vpk)[] Windows =
    [
        ("SMTX_SIGN_WINDOWS_PARAMS", "VPK_SIGN_PARAMS"),
        ("SMTX_SIGN_WINDOWS_COMMAND", "VPK_SIGN_TEMPLATE"),
        ("SMTX_SIGN_WINDOWS_AZURE", "VPK_AZURE_TRUSTED_SIGN_FILE"),
    ];

    // All of these are needed: macOS refuses a program that is signed but not notarised, just like an unsigned one.
    private static readonly (string Ours, string Vpk)[] Mac =
    [
        ("SMTX_SIGN_MAC_APP", "VPK_SIGN_APP_IDENTITY"),
        ("SMTX_SIGN_MAC_INSTALLER", "VPK_SIGN_INSTALL_IDENTITY"),
        ("SMTX_SIGN_MAC_NOTARY", "VPK_NOTARY_PROFILE"),
    ];

    private const string MacKeychain = "SMTX_SIGN_MAC_KEYCHAIN";

    /// <summary>Added to the names of files that a system would warn about. Linux does not use signatures for programs, so nothing is missing there.</summary>
    public static string Suffix(string rid, Signing? signing) => signing is null && !rid.StartsWith("linux-", StringComparison.Ordinal) ? "-unsigned" : "";

    /// <summary>Null if there is nothing to sign with.</summary>
    /// <param name="read">Reads an environment variable. Empty is the same as missing, because that is what GitHub returns for a secret that does not exist.</param>
    public static Signing? From(string rid, Func<string, string?> read)
    {
        if (rid.StartsWith("win-", StringComparison.Ordinal))
        {
            return Given(Windows) switch
            {
                [] => null,
                [var one] => new(new Dictionary<string, string> { [one.Vpk] = read(one.Ours)! }),
                var several => throw new BuildException($"There is more than one way to sign: {Names(several)}. Set only one of them."),
            };
        }

        if (!rid.StartsWith("osx-", StringComparison.Ordinal) || Given(Mac) is not { Length: > 0 } given)
        {
            return null;
        }

        if (given.Length < Mac.Length)
        {
            throw new BuildException($"To sign for macOS, this is missing: {Names([.. Mac.Except(given)])}.");
        }

        var values = given.ToDictionary(name => name.Vpk, name => read(name.Ours)!);
        if (read(MacKeychain) is { Length: > 0 } keychain)
        {
            values["VPK_KEYCHAIN"] = keychain;
        }

        return new(values);

        (string Ours, string Vpk)[] Given((string Ours, string Vpk)[] all) => [.. all.Where(name => !string.IsNullOrWhiteSpace(read(name.Ours)))];

        static string Names((string Ours, string Vpk)[] names) => string.Join(", ", names.Select(name => name.Ours));
    }
}
