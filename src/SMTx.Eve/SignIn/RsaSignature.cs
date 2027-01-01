using System.Numerics;
using System.Security.Cryptography;

namespace SMTx.Eve.SignIn;

/// <summary>Checks "RS256" signatures, which EVE uses for its tokens.</summary>
internal static class RsaSignature
{
    // States that a SHA-256 hash follows (RFC 8017, 9.2).
    private static readonly byte[] HashIsSha256 = [0x30, 0x31, 0x30, 0x0d, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05, 0x00, 0x04, 0x20];

    public static bool IsValid(byte[] signed, byte[] signature, byte[] modulus, byte[] exponent)
    {
        try
        {
            using var rsa = RSA.Create(new RSAParameters { Modulus = modulus, Exponent = exponent });
            return rsa.VerifyData(signed, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (PlatformNotSupportedException)
        {
            return IsValidByHand(signed, signature, modulus, exponent); // .NET has no RSA in a browser
        }
        catch (CryptographicException)
        {
            return false; // how macOS reports a signature of the wrong length
        }
    }

    /// <summary>The same check using only arithmetic. All of the data is public, so it does not matter how long this takes. It compares the whole text, as RFC
    /// 8017 (8.2.2) requires,
    /// instead of searching it for the hash, which has let forgeries through elsewhere.</summary>
    internal static bool IsValidByHand(byte[] signed, byte[] signature, byte[] modulus, byte[] exponent)
    {
        BigInteger n = Read(modulus), s = Read(signature);
        int length = (int)((n.GetBitLength() + 7) / 8), filling = length - 3 - HashIsSha256.Length - SHA256.HashSizeInBytes;
        if (signature.Length != length || s >= n || filling < 8)
        {
            return false;
        }

        byte[] wanted = [0, 1, .. Enumerable.Repeat((byte)0xff, filling), 0, .. HashIsSha256, .. SHA256.HashData(signed)];
        return BigInteger.ModPow(s, Read(exponent), n) == Read(wanted);

        static BigInteger Read(byte[] number) => new(number, isUnsigned: true, isBigEndian: true);
    }
}
