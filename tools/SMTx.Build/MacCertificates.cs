namespace SMTx.Build;

/// <summary>
/// Puts certificates from GitHub secrets into a keychain of their own for as long as a build runs. A developer's Mac has them in its own keychain and needs none of this.
/// </summary>
internal sealed class MacCertificates : IDisposable
{
    private const string Certificates = "SMTX_MAC_CERTIFICATES", Password = "SMTX_MAC_CERTIFICATES_PASSWORD",
        Key = "SMTX_MAC_NOTARY_KEY", KeyId = "SMTX_MAC_NOTARY_KEY_ID", Issuer = "SMTX_MAC_NOTARY_ISSUER", Profile = "smtx-notary";

    private static readonly string[] All = [Certificates, Password, Key, KeyId, Issuer];

    private readonly Repository _repo;
    private readonly string _folder;

    private MacCertificates(Repository repo, string folder) => (_repo, _folder) = (repo, folder);

    private string Keychain => Path.Combine(_folder, "smtx.keychain-db");

    /// <summary>Null if there are none.</summary>
    public static MacCertificates? Install(Repository repo, Func<string, string?> read)
    {
        string[] missing = [.. All.Where(name => string.IsNullOrWhiteSpace(read(name)))];
        if (missing.Length == All.Length)
        {
            return null;
        }

        if (missing.Length > 0)
        {
            throw new BuildException($"To sign for macOS with certificates from secrets, this is missing: {string.Join(", ", missing)}.");
        }

        var installed = new MacCertificates(repo, Directory.CreateTempSubdirectory("smtx-signing-").FullName);
        try
        {
            installed.Fill(read);
            return installed;
        }
        catch
        {
            installed.Dispose();
            throw;
        }
    }

    /// <summary>Adds where the certificates are to what the environment says.</summary>
    public Func<string, string?> Over(Func<string, string?> read) => name => name switch
    {
        "SMTX_SIGN_MAC_KEYCHAIN" => Keychain,
        "SMTX_SIGN_MAC_NOTARY" => Profile,
        _ => read(name),
    };

    public void Dispose()
    {
        try
        {
            _repo.RunQuietly("security", "delete-keychain", Keychain);
        }
        catch (BuildException)
        {
            // It was never made.
        }

        Directory.Delete(_folder, recursive: true);
    }

    private void Fill(Func<string, string?> read)
    {
        string certificates = Path.Combine(_folder, "certificates.p12"), key = Path.Combine(_folder, "notary.p8"), password = Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(certificates, Convert.FromBase64String(read(Certificates)!));
            File.WriteAllBytes(key, Convert.FromBase64String(read(Key)!));
        }
        catch (FormatException)
        {
            throw new BuildException($"{Certificates} and {Key} have to be files in Base64.");
        }

        _repo.RunQuietly("security", "create-keychain", "-p", password, Keychain);
        _repo.RunQuietly("security", "set-keychain-settings", "-lut", "3600", Keychain);
        _repo.RunQuietly("security", "unlock-keychain", "-p", password, Keychain);
        _repo.RunQuietly("security", "import", certificates, "-k", Keychain, "-P", read(Password)!, "-T", "/usr/bin/codesign", "-T", "/usr/bin/productbuild", "-T", "/usr/bin/productsign");
        _repo.RunQuietly("security", "set-key-partition-list", "-S", "apple-tool:,apple:,codesign:", "-s", "-k", password, Keychain);

        // codesign looks only in the keychains of this list.
        _repo.RunQuietly("security", "list-keychains", "-d", "user", "-s", Keychain, "login.keychain-db");
        _repo.RunQuietly("xcrun", "notarytool", "store-credentials", Profile, "--key", key, "--key-id", read(KeyId)!, "--issuer", read(Issuer)!, "--keychain", Keychain);
    }
}
