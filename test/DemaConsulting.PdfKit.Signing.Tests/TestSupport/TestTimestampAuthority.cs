using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     How the test time-stamping authority misbehaves.
/// </summary>
public enum TestTimestampFault
{
    /// <summary>A correct token.</summary>
    None,

    /// <summary>A token whose imprint is the digest of other data.</summary>
    WrongImprint,

    /// <summary>A token whose signature value was changed.</summary>
    TamperedSignature,

    /// <summary>Bytes that are not a token.</summary>
    Garbage,
}

/// <summary>
///     An in-process RFC 3161 time-stamping authority for the tests, which never uses the network.
/// </summary>
/// <remarks>
///     Tokens are TSTInfo structures signed with the test TSA certificate by System.Security.Cryptography.Pkcs, with the
///     signing-certificate-v2 attribute that RFC 3161 tokens need to be decoded. The authority counts its calls and can
///     produce faulty tokens. Thread-safe.
/// </remarks>
internal sealed class TestTimestampAuthority : IPdfTimestampClient
{
    /// <summary>
    ///     The policy object identifier the authority puts in its tokens (a private test arc).
    /// </summary>
    public const string PolicyOid = "1.3.6.1.4.1.55555.1.1";

    /// <summary>
    ///     The number of tokens issued.
    /// </summary>
    private int _calls;

    /// <summary>
    ///     Gets or sets the fault to produce.
    /// </summary>
    public TestTimestampFault Fault { get; init; }

    /// <summary>
    ///     Gets the certificate that signs the tokens, or null for the shared test TSA certificate.
    /// </summary>
    public X509Certificate2? Authority { get; init; }

    /// <summary>
    ///     Gets or sets the time the authority certifies; by default the time the authority was created, to the second,
    ///     so that a timestamp is never earlier than the signature it is made for.
    /// </summary>
    public DateTimeOffset Time { get; init; } = TruncatedNow();

    /// <inheritdoc />
    public int EstimatedTokenSize { get; init; } = 4096;

    /// <summary>
    ///     Gets the number of padding bytes to add to each token as a private extension, making tokens larger than
    ///     their estimate.
    /// </summary>
    public int PaddingSize { get; init; }

    /// <summary>
    ///     Gets the number of tokens requested so far.
    /// </summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <inheritdoc />
    public async Task<byte[]> GetTimestampTokenAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        // Behave like a remote service: complete asynchronously
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _calls);

        if (Fault == TestTimestampFault.Garbage)
        {
            return [0x30, 0x03, 0x02, 0x01, 0x00];
        }

        var imprint = Fault == TestTimestampFault.WrongImprint ? new byte[hash.Length] : hash.ToArray();
        var token = CreateToken(imprint, HashOid(digestAlgorithm), null, Time, paddingSize: PaddingSize, authority: Authority);
        if (Fault == TestTimestampFault.TamperedSignature)
        {
            token[^5] ^= 0x01;
        }

        return token;
    }

    /// <summary>
    ///     Gets the current time truncated to the second.
    /// </summary>
    /// <returns>The time.</returns>
    private static DateTimeOffset TruncatedNow()
    {
        var now = DateTimeOffset.UtcNow;
        return new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
    }

    /// <summary>
    ///     Creates a timestamp token signed by the test TSA.
    /// </summary>
    /// <param name="imprint">The message imprint.</param>
    /// <param name="hashOid">The object identifier of the imprint hash.</param>
    /// <param name="nonce">The nonce to echo, or null.</param>
    /// <param name="time">The certified time.</param>
    /// <param name="includeSigningCertificate">Whether to add the signing-certificate-v2 attribute.</param>
    /// <param name="paddingSize">The size of a private padding extension, or 0 for none.</param>
    /// <param name="authority">The certificate that signs the token, or null for the test TSA certificate.</param>
    /// <returns>The DER-encoded token.</returns>
    public static byte[] CreateToken(
        byte[] imprint,
        string hashOid,
        ReadOnlyMemory<byte>? nonce,
        DateTimeOffset time,
        bool includeSigningCertificate = true,
        int paddingSize = 0,
        X509Certificate2? authority = null)
    {
        authority ??= TestCertificates.Tsa;
        var extensions = new X509ExtensionCollection();
        if (paddingSize > 0)
        {
            var padding = new AsnWriter(AsnEncodingRules.DER);
            padding.WriteOctetString(new byte[paddingSize]);
            extensions.Add(new X509Extension(new Oid("1.3.6.1.4.1.55555.1.2"), padding.Encode(), false));
        }

        var info = new Rfc3161TimestampTokenInfo(
            new Oid(PolicyOid),
            new Oid(hashOid),
            imprint,
            RandomNumberGenerator.GetBytes(8).Select((value, index) => index == 0 ? (byte)((value & 0x7F) | 1) : value).ToArray(),
            time,
            nonce: nonce,
            extensions: paddingSize > 0 ? extensions : null);
        var content = new ContentInfo(new Oid("1.2.840.113549.1.9.16.1.4"), info.Encode());
        var cms = new SignedCms(content, detached: false);
        var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, authority)
        {
            IncludeOption = X509IncludeOption.EndCertOnly,
            DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1"),
        };
        if (includeSigningCertificate)
        {
            signer.SignedAttributes.Add(new AsnEncodedData(
                new Oid("1.2.840.113549.1.9.16.2.47"), SigningCertificateV2(authority)));
        }

        cms.ComputeSignature(signer);
        return cms.Encode();
    }

    /// <summary>
    ///     Gets the object identifier of a digest algorithm.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The dotted identifier.</returns>
    public static string HashOid(PdfDigestAlgorithm algorithm) => algorithm switch
    {
        PdfDigestAlgorithm.Sha384 => "2.16.840.1.101.3.4.2.2",
        PdfDigestAlgorithm.Sha512 => "2.16.840.1.101.3.4.2.3",
        _ => "2.16.840.1.101.3.4.2.1",
    };

    /// <summary>
    ///     Encodes a SigningCertificateV2 value naming a certificate by its SHA-256 hash.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The DER encoding.</returns>
    public static byte[] SigningCertificateV2(X509Certificate2 certificate)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            writer.WriteOctetString(SHA256.HashData(certificate.RawData));
        }

        return writer.Encode();
    }
}
