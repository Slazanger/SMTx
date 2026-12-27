namespace SMTx.Build.Tests;

public sealed class AndroidPackageTests
{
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
        Assert.Empty(AndroidPackage.SigningArguments(_ => ""));
        Assert.Contains("SMTX_SIGN_ANDROID_PASSWORD", Assert.Throws<BuildException>(() => AndroidPackage.SigningArguments(given.GetValueOrDefault)).Message, StringComparison.Ordinal);

        given["SMTX_SIGN_ANDROID_PASSWORD"] = "very-secret";
        string all = string.Join(' ', AndroidPackage.SigningArguments(given.GetValueOrDefault));
        Assert.Contains("-p:AndroidSigningKeyAlias=smtx", all, StringComparison.Ordinal);
        Assert.DoesNotContain("very-secret", all, StringComparison.Ordinal);
    }
}
