namespace SMTx.Build.Tests;

public sealed class AndroidPackageTests
{
    private const string Development = "0.0.1-dev.gabcdef12";

    [Theory]
    [InlineData("0.0.1-dev.gabcdef12", 1)]
    [InlineData("1.0.0-beta.1", 1_000_000)]
    [InlineData("1.2.3", 1_002_003)]
    public void A_higher_version_has_a_higher_number(string version, int number) => Assert.Equal(number, AndroidPackage.NumberOf(version));

    [Fact]
    public void A_version_that_would_overtake_the_next_is_refused() => Assert.Throws<BuildException>(() => AndroidPackage.NumberOf("1.1000.0"));

    [Fact]
    public void The_name_says_when_the_key_is_not_ours() =>
        Assert.Equal(("SMTx-1.2.3-android-arm64.apk", "SMTx-1.2.3-android-arm64-test-key.apk"), (AndroidPackage.NameOf("android-arm64", "1.2.3", true), AndroidPackage.NameOf("android-arm64", "1.2.3", false)));

    [Fact]
    public void Signing_needs_everything_and_never_shows_the_password()
    {
        var given = new Dictionary<string, string> { ["SMTX_SIGN_ANDROID_KEYSTORE"] = "keys.p12", ["SMTX_SIGN_ANDROID_ALIAS"] = "smtx" };
        Assert.Empty(AndroidPackage.SigningArguments(Development, _ => ""));
        Assert.Contains("SMTX_SIGN_ANDROID_PASSWORD", Assert.Throws<BuildException>(() => AndroidPackage.SigningArguments(Development, given.GetValueOrDefault)).Message, StringComparison.Ordinal);

        given["SMTX_SIGN_ANDROID_PASSWORD"] = "very-secret";
        string all = string.Join(' ', AndroidPackage.SigningArguments("1.2.3", given.GetValueOrDefault));
        Assert.Contains("-p:AndroidSigningKeyAlias=smtx", all, StringComparison.Ordinal);
        Assert.DoesNotContain("very-secret", all, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1.2.3")]
    [InlineData("1.0.0-beta.1")]
    public void A_release_without_our_key_is_refused(string version) =>
        Assert.Contains("our key", Assert.Throws<BuildException>(() => AndroidPackage.SigningArguments(version, _ => "")).Message, StringComparison.Ordinal);

    [Fact]
    public void A_key_store_from_a_secret_is_a_file_only_while_it_is_needed()
    {
        var given = new Dictionary<string, string> { [AndroidKeys.Secret] = Convert.ToBase64String([1, 2, 3]), ["SMTX_SIGN_ANDROID_ALIAS"] = "smtx" };
        string file;
        using (var keys = AndroidKeys.Install(given.GetValueOrDefault))
        {
            var read = keys!.Over(given.GetValueOrDefault);
            file = read(AndroidPackage.Keys)!;
            Assert.Equal([1, 2, 3], File.ReadAllBytes(file));
            Assert.Equal("smtx", read("SMTX_SIGN_ANDROID_ALIAS"));
        }

        Assert.False(Directory.Exists(Path.GetDirectoryName(file)));
    }

    [Fact]
    public void A_secret_that_is_missing_or_not_a_file_is_noticed()
    {
        Assert.Null(AndroidKeys.Install(_ => ""));
        string message = Assert.Throws<BuildException>(() => AndroidKeys.Install(_ => "not base64!")).Message;
        Assert.Contains(AndroidKeys.Secret, message, StringComparison.Ordinal);
        Assert.DoesNotContain("not base64!", message, StringComparison.Ordinal);
    }
}
