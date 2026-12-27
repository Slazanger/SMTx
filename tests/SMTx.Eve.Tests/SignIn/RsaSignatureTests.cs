using System.Security.Cryptography;
using SMTx.Eve.SignIn;

namespace SMTx.Eve.Tests.SignIn;

/// <summary>A browser has no RSA of its own, so the check by hand has to say the same as the one of the system.</summary>
public sealed class RsaSignatureTests
{
    private readonly byte[] _text = "header.claims"u8.ToArray();

    [Theory]
    [InlineData(2048)]
    [InlineData(3072)]
    [InlineData(4096)]
    public void A_good_signature_passes_and_a_changed_one_does_not(int bits)
    {
        using var rsa = RSA.Create(bits);
        var key = rsa.ExportParameters(false);
        byte[] good = rsa.SignData(_text, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Assert.True(Check(_text, good));
        Assert.False(Check("header.other"u8.ToArray(), good));
        for (int i = 0; i < good.Length; i += 17)
        {
            byte[] changed = [.. good];
            changed[i] ^= 1;
            Assert.False(Check(_text, changed));
        }

        Assert.False(Check(_text, []));
        Assert.False(Check(_text, good[1..]));
        Assert.False(Check(_text, [0, .. good]));
        Assert.False(Check(_text, new byte[good.Length]));
        Assert.False(Check(_text, [.. key.Modulus!]));
        Assert.False(Check(_text, rsa.SignData(_text, HashAlgorithmName.SHA512, RSASignaturePadding.Pkcs1)));
        Assert.False(Check(_text, rsa.SignData(_text, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)));

        bool Check(byte[] text, byte[] signature)
        {
            bool byHand = RsaSignature.IsValidByHand(text, signature, key.Modulus!, key.Exponent!);
            Assert.Equal(RsaSignature.IsValid(text, signature, key.Modulus!, key.Exponent!), byHand);
            return byHand;
        }
    }
}
