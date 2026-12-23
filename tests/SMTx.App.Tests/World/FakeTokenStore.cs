using System.Collections.Concurrent;
using SMTx.App.Characters;
using SMTx.Core.Characters;

namespace SMTx.App.Tests.World;

/// <summary>Stands in for the operating system's credential store.</summary>
internal sealed class FakeTokenStore : ITokenStore
{
    public ConcurrentDictionary<CharacterId, string> Tokens { get; } = [];

    public bool IsLocked { get; set; }

    public Task<string?> LoadAsync(CharacterId character, CancellationToken cancel) =>
        IsLocked ? Task.FromException<string?>(new TokenStoreException("Locked.")) : Task.FromResult(Tokens.GetValueOrDefault(character));

    public Task SaveAsync(CharacterId character, string token, CancellationToken cancel)
    {
        Tokens[character] = token;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(CharacterId character, CancellationToken cancel)
    {
        Tokens.TryRemove(character, out _);
        return Task.CompletedTask;
    }
}
