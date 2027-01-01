using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using SMTx.App;
using SMTx.Core.Characters;

namespace SMTx.Desktop;

/// <summary>
/// The macOS login keychain. Uses the older functions of the Security framework, which do not need a signed app. The "security" program would also work,
/// but it takes the password on its command line, where other programs can read it.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe partial class MacTokenStore : ITokenStore
{
    private const string Library = "/System/Library/Frameworks/Security.framework/Security", Foundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const int NotFound = -25300;

    private static readonly byte[] Service = "SMTx EVE sign-in"u8.ToArray();

    public Task<string?> LoadAsync(CharacterId character, CancellationToken cancel) => Task.Run(() => Load(character), cancel);

    public Task SaveAsync(CharacterId character, string token, CancellationToken cancel) => Task.Run(() => Save(character, token), cancel);

    public Task DeleteAsync(CharacterId character, CancellationToken cancel) => Task.Run(() => Delete(character), cancel);

    private static string? Load(CharacterId character)
    {
        byte[] account = Encoding.UTF8.GetBytes(character.ToString());
        uint length;
        byte* data;
        int status = SecKeychainFindGenericPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, &length, &data, null);
        if (status == NotFound)
        {
            return null;
        }

        Check(status);
        try
        {
            return Encoding.UTF8.GetString(data, (int)length);
        }
        finally
        {
            _ = SecKeychainItemFreeContent(0, data);
        }
    }

    private static void Save(CharacterId character, string token)
    {
        byte[] account = Encoding.UTF8.GetBytes(character.ToString()), secret = Encoding.UTF8.GetBytes(token);
        try
        {
            nint item;
            int status = SecKeychainFindGenericPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, null, null, &item);
            if (status == NotFound)
            {
                Check(SecKeychainAddGenericPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, (uint)secret.Length, secret, 0));
                return;
            }

            Check(status);
            status = SecKeychainItemModifyAttributesAndData(item, 0, (uint)secret.Length, secret);
            CFRelease(item);
            Check(status);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static void Delete(CharacterId character)
    {
        byte[] account = Encoding.UTF8.GetBytes(character.ToString());
        nint item;
        int status = SecKeychainFindGenericPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, null, null, &item);
        if (status != NotFound)
        {
            Check(status);
            status = SecKeychainItemDelete(item);
            CFRelease(item);
            Check(status);
        }
    }

    private static void Check(int status)
    {
        if (status != 0)
        {
            throw new TokenStoreException($"Keychain: error {status}");
        }
    }

    [LibraryImport(Library)]
    private static partial int SecKeychainFindGenericPassword(nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, uint* length, byte** data, nint* item);

    [LibraryImport(Library)]
    private static partial int SecKeychainAddGenericPassword(nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, uint length, byte[] data, nint item);

    [LibraryImport(Library)]
    private static partial int SecKeychainItemModifyAttributesAndData(nint item, nint attributes, uint length, byte[] data);

    [LibraryImport(Library)]
    private static partial int SecKeychainItemDelete(nint item);

    [LibraryImport(Library)]
    private static partial int SecKeychainItemFreeContent(nint attributes, void* data);

    [LibraryImport(Foundation)]
    private static partial void CFRelease(nint item);
}
