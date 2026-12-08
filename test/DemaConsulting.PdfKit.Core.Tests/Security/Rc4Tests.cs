using System.Text;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Core.Tests.Security;

/// <summary>
///     Unit tests for the Rc4 unit.
/// </summary>
/// <remarks>
///     The known-answer values come from RFC 6229 (key stream test vectors) and from the widely published
///     RC4 examples, so they are independent of PdfKit.
/// </remarks>
public class Rc4Tests
{
    /// <summary>
    ///     Proves that the key stream of the RFC 6229 40-bit key matches the published vectors, including
    ///     offsets past the first 4 KiB.
    /// </summary>
    [Fact]
    public void Rc4_Transform_Rfc6229Key40Bits_MatchesKeyStream()
    {
        // Arrange: the 40-bit key 01 02 03 04 05 and zero data, so the output is the key stream itself
        byte[] key = [0x01, 0x02, 0x03, 0x04, 0x05];
        var zeros = new byte[4112];

        // Act: generate the key stream
        var stream = Rc4.Transform(key, zeros);

        // Assert: the published 16-byte blocks at offsets 0, 16, 240, 256, 4080, and 4096
        Assert.Equal(Convert.FromHexString("B2396305F03DC027CCC3524A0A1118A8"), stream[..16]);
        Assert.Equal(Convert.FromHexString("6982944F18FC82D589C403A47A0D0919"), stream[16..32]);
        Assert.Equal(Convert.FromHexString("28CB1132C96CE286421DCAADB8B69EAE"), stream[240..256]);
        Assert.Equal(Convert.FromHexString("1CFCF62B03EDDB641D77DFCF7F8D8C93"), stream[256..272]);
        Assert.Equal(Convert.FromHexString("068326A2118416D21F9D04B2CD1CA050"), stream[4080..4096]);
        Assert.Equal(Convert.FromHexString("FF25B58995996707E51FBDF08B34D875"), stream[4096..4112]);
    }

    /// <summary>
    ///     Proves that the key stream of the RFC 6229 128-bit key matches the published vectors.
    /// </summary>
    [Fact]
    public void Rc4_Transform_Rfc6229Key128Bits_MatchesKeyStream()
    {
        // Arrange: the 128-bit key 01 02 ... 10 and zero data
        byte[] key = [.. Enumerable.Range(1, 16).Select(i => (byte)i)];
        var zeros = new byte[272];

        // Act: generate the key stream
        var stream = Rc4.Transform(key, zeros);

        // Assert: the published 16-byte blocks at offsets 0, 16, 240, and 256
        Assert.Equal(Convert.FromHexString("9AC7CC9A609D1EF7B2932899CDE41B97"), stream[..16]);
        Assert.Equal(Convert.FromHexString("5248C4959014126A6E8A84F11D1A9E1C"), stream[16..32]);
        Assert.Equal(Convert.FromHexString("065902E4B620F6CC36C8589F66432F2B"), stream[240..256]);
        Assert.Equal(Convert.FromHexString("D39D566BC6BCE3010768151549F3873F"), stream[256..272]);
    }

    /// <summary>
    ///     Proves that the published plaintext examples encrypt to their published ciphertexts.
    /// </summary>
    /// <param name="key">The ASCII key.</param>
    /// <param name="plaintext">The ASCII plaintext.</param>
    /// <param name="ciphertext">The expected ciphertext in hexadecimal.</param>
    [Theory]
    [InlineData("Key", "Plaintext", "BBF316E8D940AF0AD3")]
    [InlineData("Secret", "Attack at dawn", "45A01F645FC35B383552544B9BF5")]
    public void Rc4_Transform_PublishedExamples_ProduceCiphertext(string key, string plaintext, string ciphertext)
    {
        // Arrange: the ASCII key and plaintext
        var keyBytes = Encoding.ASCII.GetBytes(key);
        var plainBytes = Encoding.ASCII.GetBytes(plaintext);

        // Act: encrypt
        var encrypted = Rc4.Transform(keyBytes, plainBytes);

        // Assert: the published ciphertext
        Assert.Equal(Convert.FromHexString(ciphertext), encrypted);
    }

    /// <summary>
    ///     Proves that applying the transform twice with the same key restores the data, so the one operation
    ///     both encrypts and decrypts.
    /// </summary>
    [Fact]
    public void Rc4_Transform_AppliedTwice_RestoresData()
    {
        // Arrange: a key and varied data
        byte[] key = [0x13, 0x57, 0x9B, 0xDF];
        byte[] data = [.. Enumerable.Range(0, 1000).Select(i => (byte)(i * 7))];

        // Act: encrypt, then decrypt
        var restored = Rc4.Transform(key, Rc4.Transform(key, data));

        // Assert: the data is restored and the input untouched
        Assert.Equal(data, restored);
        Assert.Equal((byte)7, data[1]);
    }

    /// <summary>
    ///     Proves that empty data yields an empty result.
    /// </summary>
    [Fact]
    public void Rc4_Transform_EmptyData_ReturnsEmpty()
    {
        // Arrange: a key and no data
        byte[] key = [0x01];

        // Act: transform nothing
        var result = Rc4.Transform(key, []);

        // Assert: nothing is produced
        Assert.Empty(result);
    }

    /// <summary>
    ///     Proves that the longest allowed key of 256 bytes is accepted.
    /// </summary>
    [Fact]
    public void Rc4_Transform_KeyOf256Bytes_IsAccepted()
    {
        // Arrange: a 256-byte key
        byte[] key = [.. Enumerable.Range(0, 256).Select(i => (byte)i)];

        // Act: transform some data
        var result = Rc4.Transform(key, new byte[8]);

        // Assert: a key stream of the requested length is produced
        Assert.Equal(8, result.Length);
    }

    /// <summary>
    ///     Proves that an empty key and a key longer than 256 bytes are rejected.
    /// </summary>
    /// <param name="keyLength">The invalid key length.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public void Rc4_Transform_InvalidKeyLength_ThrowsArgumentException(int keyLength)
    {
        // Arrange: a key of invalid length
        var key = new byte[keyLength];

        // Act / Assert: the key is rejected
        Assert.Throws<ArgumentException>(() => Rc4.Transform(key, new byte[4]));
    }
}
