using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using SMTx.App;
using SMTx.Core.Characters;

namespace SMTx.Desktop;

/// <summary>Windows Credential Manager. Only the player's own Windows account can read it.</summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class WindowsTokenStore : ITokenStore
{
    private const uint Generic = 1, OnThisComputer = 2;
    private const int NotFound = 1168, LongestBlob = 5 * 512;

    public Task<string?> LoadAsync(CharacterId character, CancellationToken cancel) => Task.Run(() => Load(character), cancel);

    public Task SaveAsync(CharacterId character, string token, CancellationToken cancel) => Task.Run(() => Save(character, token), cancel);

    public Task DeleteAsync(CharacterId character, CancellationToken cancel) => Task.Run(() => Delete(character), cancel);

    private static string NameOf(CharacterId character) => $"SMTx EVE sign-in {character}";

    private static string? Load(CharacterId character)
    {
        if (CredReadW(NameOf(character), Generic, 0, out var found) == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            return error == NotFound ? null : throw Problem(error);
        }

        try
        {
            return Encoding.UTF8.GetString(found->Blob, (int)found->BlobSize);
        }
        finally
        {
            CredFree(found);
        }
    }

    private static void Save(CharacterId character, string token)
    {
        byte[] blob = Encoding.UTF8.GetBytes(token);
        if (blob.Length > LongestBlob)
        {
            throw new TokenStoreException($"Windows keeps at most {LongestBlob} bytes.");
        }

        try
        {
            fixed (char* name = NameOf(character), user = character.ToString())
            fixed (byte* bytes = blob)
            {
                var credential = new Credential { Type = Generic, TargetName = name, BlobSize = (uint)blob.Length, Blob = bytes, Persist = OnThisComputer, UserName = user };
                if (CredWriteW(&credential, 0) == 0)
                {
                    throw Problem(Marshal.GetLastPInvokeError());
                }
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(blob);
        }
    }

    private static void Delete(CharacterId character)
    {
        if (CredDeleteW(NameOf(character), Generic, 0) == 0 && Marshal.GetLastPInvokeError() is var error && error != NotFound)
        {
            throw Problem(error);
        }
    }

    private static TokenStoreException Problem(int error) => new(new Win32Exception(error).Message);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CredReadW(string name, uint type, uint flags, out Credential* found);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    private static partial int CredWriteW(Credential* credential, uint flags);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CredDeleteW(string name, uint type, uint flags);

    [LibraryImport("advapi32.dll")]
    private static partial void CredFree(Credential* credential);

    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public char* TargetName;
        public char* Comment;
        public long LastWritten;
        public uint BlobSize;
        public byte* Blob;
        public uint Persist;
        public uint AttributeCount;
        public void* Attributes;
        public char* TargetAlias;
        public char* UserName;
    }
}
