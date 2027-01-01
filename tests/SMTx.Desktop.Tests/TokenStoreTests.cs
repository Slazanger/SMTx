using System.Runtime.Versioning;
using SMTx.App;
using SMTx.Core.Characters;

namespace SMTx.Desktop.Tests;

public sealed class TokenStoreTests
{
    // Not an ID that EVE gives to characters, so that no real sign-in is touched.
    private static readonly CharacterId Nobody = new(-Random.Shared.NextInt64(1, long.MaxValue));

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task Windows_keeps_replaces_and_forgets_a_token()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has the Credential Manager.");
        await CheckAsync(new WindowsTokenStore());
        await Assert.ThrowsAsync<TokenStoreException>(() => new WindowsTokenStore().SaveAsync(Nobody, new string('x', 5000), TestContext.Current.CancellationToken));
    }

    [Fact]
    [SupportedOSPlatform("linux")]
    public async Task Linux_gives_the_token_to_the_input_and_never_to_the_command_line()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "A script in the place of secret-tool, which needs a desktop.");
        string folder = Directory.CreateTempSubdirectory("smtx-").FullName, script = Path.Combine(folder, "secret-tool");
        try
        {
            await File.WriteAllTextAsync(script, """
                #!/bin/sh
                cd "$(dirname "$0")"
                echo "$@" >> asked
                case "$1" in
                  store) cat > kept ;;
                  lookup) [ -f kept ] && cat kept || exit 1 ;;
                  clear) rm -f kept ;;
                esac
                """.ReplaceLineEndings("\n"), TestContext.Current.CancellationToken); // Linux cannot run a script with Windows line endings
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            await CheckAsync(new LinuxTokenStore(script));
            string asked = await File.ReadAllTextAsync(Path.Combine(folder, "asked"), TestContext.Current.CancellationToken);
            Assert.DoesNotContain("example-token", asked, StringComparison.Ordinal);
            Assert.Contains($"character {Nobody}", asked, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    [SupportedOSPlatform("macos")]
    public async Task The_keychain_of_macOS_keeps_replaces_and_forgets_a_token()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has it.");
        await CheckAsync(new MacTokenStore());
    }

    private static async Task CheckAsync(ITokenStore store)
    {
        var cancel = TestContext.Current.CancellationToken;
        try
        {
            Assert.Null(await store.LoadAsync(Nobody, cancel));
            await store.SaveAsync(Nobody, "example-token-1", cancel);
            Assert.Equal("example-token-1", await store.LoadAsync(Nobody, cancel));
            await store.SaveAsync(Nobody, "example-token-2-ö", cancel);
            Assert.Equal("example-token-2-ö", await store.LoadAsync(Nobody, cancel));
        }
        finally
        {
            await store.DeleteAsync(Nobody, cancel);
        }

        Assert.Null(await store.LoadAsync(Nobody, cancel));
        await store.DeleteAsync(Nobody, cancel); // deleting twice does no harm
    }
}
