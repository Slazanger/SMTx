using System.Numerics;
using System.Security.Cryptography;

namespace SMTx.Eve.SignIn;

/// <summary>Checks signatures of the kind "RS256", which EVE puts on its tokens.</summary>
internal static class RsaSignature
{
    // Says that what follows is a SHA-256 hash (RFC 8017, 9.2).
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
            return false; // macOS says it this way when a signature has the wrong length
        }
    }

    /// <summary>The same with nothing but arithmetic. Everything in it is public, so it does not matter how long it takes. It compares all of the text, as RFC 8017 (8.2.2) wants,
    /// instead of searching for the hash in it, which has let forgeries through elsewhere.</summary>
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
