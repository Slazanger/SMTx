using System.Text;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using SMTx.App;
using SMTx.Core.Characters;

namespace SMTx.Android;

/// <summary>
/// Android has no store for passwords of apps, only one for keys. So each sign-in is a file that only this app can read, locked with a key that never leaves the Android Keystore.
/// Without that key, the file is worth nothing.
/// </summary>
/// <param name="folder">Must not be part of a backup.</param>
internal sealed class AndroidTokenStore(string folder) : ITokenStore
{
    private const string Store = "AndroidKeyStore", KeyName = "SMTx EVE sign-in", Lock = "AES/GCM/NoPadding";
    private const int TagBits = 128;

    // The key is made once, and a file is not written and read at the same time.
    private readonly System.Threading.Lock _lock = new();

    public Task<string?> LoadAsync(CharacterId character, CancellationToken cancel) => RunAsync(() => Load(PathOf(character)), cancel);

    public Task SaveAsync(CharacterId character, string token, CancellationToken cancel) => RunAsync(() => Save(PathOf(character), token), cancel);

    public Task DeleteAsync(CharacterId character, CancellationToken cancel) => RunAsync(() => Delete(PathOf(character)), cancel);

    private string PathOf(CharacterId character) => Path.Combine(folder, $"{character.Value}.bin");

    private Task<T> RunAsync<T>(Func<T> work, CancellationToken cancel) => Task.Run(() =>
    {
        lock (_lock)
        {
            try
            {
                return work();
            }
            catch (Exception error) when (error is GeneralSecurityException or Java.Lang.RuntimeException or IOException or UnauthorizedAccessException)
            {
                throw new TokenStoreException(error.Message);
            }
        }
    }, cancel);

    private static string? Load(string path)
    {
        // First how long the part made by chance is, then that part, then the token.
        if (!File.Exists(path) || File.ReadAllBytes(path) is not [byte length and > 0, .. { } rest] || rest.Length <= length || Key(make: false) is not { } key)
        {
            return null;
        }

        using var cipher = Cipher.GetInstance(Lock)!;
        cipher.Init(CipherMode.DecryptMode, key, new GCMParameterSpec(TagBits, rest[..length]));
        return Encoding.UTF8.GetString(cipher.DoFinal(rest[length..])!);
    }

    private bool Save(string path, string token)
    {
        using var cipher = Cipher.GetInstance(Lock)!;
        cipher.Init(CipherMode.EncryptMode, Key(make: true));
        byte[] start = cipher.GetIV()!, text = cipher.DoFinal(Encoding.UTF8.GetBytes(token))!;
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(path + ".new", [(byte)start.Length, .. start, .. text]);
        File.Move(path + ".new", path, overwrite: true);
        return true;
    }

    private static bool Delete(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return true;
    }

    private static IKey? Key(bool make)
    {
        using var store = KeyStore.GetInstance(Store)!;
        store.Load(null);
        if (store.GetKey(KeyName, null) is { } key)
        {
            return key;
        }

        if (!make)
        {
            return null;
        }

        using var maker = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Store)!;
        maker.Init(new KeyGenParameterSpec.Builder(KeyName, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)!.SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!.SetKeySize(256)!.Build());
        return maker.GenerateKey();
    }
}
