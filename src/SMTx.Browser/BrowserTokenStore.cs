using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using SMTx.App;
using SMTx.Core.Characters;

namespace SMTx.Browser;

/// <summary>
/// Stores sign-ins in the browser's database, encrypted with a key that the browser created and never reveals. A copy of the database is useless without this browser.
/// </summary>
internal sealed class BrowserTokenStore : ITokenStore
{
    public Task<string?> LoadAsync(CharacterId character, CancellationToken cancel) => TryAsync(() => Page.LoadSecretAsync(NameOf(character)));

    public Task SaveAsync(CharacterId character, string token, CancellationToken cancel) => TryAsync(async () =>
    {
        await Page.SaveSecretAsync(NameOf(character), token);
        return true;
    });

    public Task DeleteAsync(CharacterId character, CancellationToken cancel) => TryAsync(async () =>
    {
        await Page.DeleteSecretAsync(NameOf(character));
        return true;
    });

    private static string NameOf(CharacterId character) => character.Value.ToString(CultureInfo.InvariantCulture);

    private static async Task<T> TryAsync<T>(Func<Task<T>> work)
    {
        try
        {
            return await work();
        }
        catch (JSException error)
        {
            throw new TokenStoreException(error.Message);
        }
    }
}
