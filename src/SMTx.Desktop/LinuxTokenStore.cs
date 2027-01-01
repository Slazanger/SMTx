using System.ComponentModel;
using System.Diagnostics;
using SMTx.App;
using SMTx.Core.Characters;

namespace SMTx.Desktop;

/// <summary>
/// The Secret Service on Linux desktops (GNOME Keyring, KWallet, KeePassXC), through "secret-tool" from libsecret. The token is passed through standard
/// input, never on the command line, which other programs can read.
/// </summary>
internal sealed class LinuxTokenStore : ITokenStore
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2); // the player may have to unlock the keyring

    private readonly string _program;

    internal LinuxTokenStore(string program) => _program = program;

    /// <summary>Null if "secret-tool" is not installed.</summary>
    public static LinuxTokenStore? Find() => Commands.Find("secret-tool") is { } program ? new(program) : null;

    public async Task<string?> LoadAsync(CharacterId character, CancellationToken cancel)
    {
        var (code, output, problem) = await RunAsync(null, ["lookup", .. Keys(character)], cancel).ConfigureAwait(false);

        // "secret-tool" prints nothing at all if the secret does not exist.
        return code == 0 && output.Length > 0 ? output : problem.Length == 0 ? null : throw new TokenStoreException(problem);
    }

    public async Task SaveAsync(CharacterId character, string token, CancellationToken cancel)
    {
        var (code, _, problem) = await RunAsync(token, ["store", "--label", $"SMTx EVE sign-in {character}", .. Keys(character)], cancel).ConfigureAwait(false);
        if (code != 0)
        {
            throw new TokenStoreException(problem.Length > 0 ? problem : $"secret-tool: {code}");
        }
    }

    public async Task DeleteAsync(CharacterId character, CancellationToken cancel)
    {
        var (_, _, problem) = await RunAsync(null, ["clear", .. Keys(character)], cancel).ConfigureAwait(false);
        if (problem.Length > 0)
        {
            throw new TokenStoreException(problem);
        }
    }

    private static string[] Keys(CharacterId character) => ["application", "SMTx", "character", character.ToString()];

    private async Task<(int Code, string Output, string Problem)> RunAsync(string? input, string[] arguments, CancellationToken cancel)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        patience.CancelAfter(Patience);
        Process? process = null;
        try
        {
            process = Process.Start(new ProcessStartInfo(_program, arguments)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            }) ?? throw new TokenStoreException("secret-tool did not start.");
            var (output, problem) = (process.StandardOutput.ReadToEndAsync(patience.Token), process.StandardError.ReadToEndAsync(patience.Token));
            if (input is not null)
            {
                await process.StandardInput.WriteAsync(input.AsMemory(), patience.Token).ConfigureAwait(false);
            }

            process.StandardInput.Close();
            await process.WaitForExitAsync(patience.Token).ConfigureAwait(false);
            return (process.ExitCode, (await output.ConfigureAwait(false)).TrimEnd('\n'), (await problem.ConfigureAwait(false)).Trim());
        }
        catch (Exception error) when (error is Win32Exception or IOException)
        {
            throw new TokenStoreException($"secret-tool: {error.Message}");
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new TokenStoreException("secret-tool did not answer.");
        }
        finally
        {
            Commands.Stop(ref process);
        }
    }
}
