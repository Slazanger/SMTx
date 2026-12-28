namespace SMTx.Build.Tests;

public sealed class SigningTests
{
    [Theory]
    [InlineData("win-x64", "-unsigned")]
    [InlineData("osx-arm64", "-unsigned")]
    [InlineData("linux-x64", "")]
    public void Without_certificates_the_name_says_so(string rid, string suffix)
    {
        Assert.Null(Signing.From(rid, _ => ""));
        Assert.Equal(suffix, Signing.Suffix(rid, null));
    }

    [Fact]
    public void Windows_takes_one_way_to_sign()
    {
        var signing = Signing.From("win-x64", Given(("SMTX_SIGN_WINDOWS_PARAMS", "/sha1 AB /fd sha256")));
        Assert.Equal(new Dictionary<string, string> { ["VPK_SIGN_PARAMS"] = "/sha1 AB /fd sha256" }, signing!.ForVpk);
        Assert.Equal("", Signing.Suffix("win-x64", signing));

        var error = Assert.Throws<BuildException>(() => Signing.From("win-x64", Given(("SMTX_SIGN_WINDOWS_PARAMS", "secret"), ("SMTX_SIGN_WINDOWS_AZURE", "file"))));
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Half_of_what_macOS_needs_is_an_error_and_not_an_unsigned_package()
    {
        var error = Assert.Throws<BuildException>(() => Signing.From("osx-arm64", Given(("SMTX_SIGN_MAC_APP", "Developer ID Application: Somebody"))));
        Assert.Contains("SMTX_SIGN_MAC_INSTALLER, SMTX_SIGN_MAC_NOTARY", error.Message, StringComparison.Ordinal);

        var signing = Signing.From("osx-arm64", Given(("SMTX_SIGN_MAC_APP", "a"), ("SMTX_SIGN_MAC_INSTALLER", "b"), ("SMTX_SIGN_MAC_NOTARY", "c"), ("SMTX_SIGN_MAC_KEYCHAIN", "d")));
        Assert.Equal(["VPK_KEYCHAIN", "VPK_NOTARY_PROFILE", "VPK_SIGN_APP_IDENTITY", "VPK_SIGN_INSTALL_IDENTITY"], signing!.ForVpk.Keys.Order());
    }

    [Fact]
    public void Certificates_of_one_system_do_not_reach_another() =>
        Assert.Null(Signing.From("linux-x64", Given(("SMTX_SIGN_WINDOWS_PARAMS", "a"), ("SMTX_SIGN_MAC_APP", "b"))));

    [Fact]
    public void Certificates_from_secrets_are_all_there_or_none()
    {
        var repo = Repository.Find();
        Assert.Null(MacCertificates.Install(repo, _ => ""));
        var error = Assert.Throws<BuildException>(() => MacCertificates.Install(repo, Given(("SMTX_MAC_CERTIFICATES_PASSWORD", "hush"))));
        Assert.Contains("SMTX_MAC_NOTARY_KEY", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("hush", error.Message, StringComparison.Ordinal);
    }

    private static Func<string, string?> Given(params (string Name, string Value)[] variables) => name => variables.FirstOrDefault(variable => variable.Name == name).Value;
}
