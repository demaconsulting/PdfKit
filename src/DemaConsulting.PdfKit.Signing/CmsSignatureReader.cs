using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What reading a CMS signature found: its signer, certificates, algorithms, attributes, and the results of its
///     checks.
/// </summary>
internal sealed class CmsSignatureContent
{
    /// <summary>
    ///     Gets a value indicating whether the CMS decoded as a SignedData with exactly one SignerInfo.
    /// </summary>
    public bool IsDecoded { get; init; }

    /// <summary>
    ///     Gets the description of the decoding problem, or null when it decoded.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    ///     Gets the signer certificate, or null when the CMS does not embed it.
    /// </summary>
    public X509Certificate2? SignerCertificate { get; init; }

    /// <summary>
    ///     Gets the certificates embedded in the CMS.
    /// </summary>
    public IReadOnlyList<X509Certificate2> Certificates { get; init; } = [];

    /// <summary>
    ///     Gets the digest algorithm object identifier of the SignerInfo.
    /// </summary>
    public string? DigestAlgorithmOid { get; init; }

    /// <summary>
    ///     Gets the signature algorithm object identifier of the SignerInfo.
    /// </summary>
    public string? SignatureAlgorithmOid { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the digest algorithm is SHA-1, which is broken for signatures.
    /// </summary>
    public bool IsDigestWeak { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the digest algorithm is one the reader can compute.
    /// </summary>
    public bool IsDigestSupported { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the messageDigest attribute equals the digest of the signed bytes.
    /// </summary>
    public bool IsDigestValid { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the signature verifies (System.Security.Cryptography.Pkcs checks the
    ///     signature over the signed attributes and the message digest against the signed bytes).
    /// </summary>
    public bool IsSignatureValid { get; init; }

    /// <summary>
    ///     Gets whether a signing-certificate or signing-certificate-v2 attribute binds the signer certificate:
    ///     true when it matches, false when it names another certificate or is malformed, null when absent.
    /// </summary>
    public bool? IsSigningCertificateBound { get; init; }

    /// <summary>
    ///     Gets the signing-time signed attribute, or null when absent.
    /// </summary>
    public DateTimeOffset? SigningTime { get; init; }

    /// <summary>
    ///     Gets the signature value of the SignerInfo, which a signature timestamp certifies.
    /// </summary>
    public byte[] SignatureValue { get; init; } = [];

    /// <summary>
    ///     Gets the encoded signature timestamp token from the unsigned attributes, or null when absent.
    /// </summary>
    public byte[]? TimestampToken { get; init; }
}

/// <summary>
///     Reads and checks the CMS SignedData of a PDF signature.
/// </summary>
/// <remarks>
///     <para>
///         The CMS comes from an untrusted file, so decoding is bounded by the caller (the size of the signature
///         contents is checked before this reader is called) and every decoding failure is reported as a problem
///         rather than thrown. Decoding and the signature check use System.Security.Cryptography.Pkcs
///         (<see cref="SignedCms"/>); the signature is checked with <c>verifySignatureOnly</c>, so no trust is
///         implied: certificate trust is a separate, caller-controlled step.
///     </para>
///     <para>
///         The reader computes the digest of the signed bytes itself and compares it with the messageDigest
///         attribute, so a changed document is reported as a digest mismatch even before the signature is checked;
///         it also checks the ESS signing-certificate binding, which PAdES requires. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CmsSignatureReader
{
    /// <summary>
    ///     Reads a CMS signature and checks it against the bytes it signs.
    /// </summary>
    /// <param name="encoded">The DER or BER encoded ContentInfo.</param>
    /// <param name="signedBytes">Supplies the signed bytes (the ByteRange data) when they are needed.</param>
    /// <returns>
    ///     The findings; never throws for malformed content, and whatever the platform's cryptography reports for it
    ///     (<see cref="CryptographicException"/>, <see cref="ArgumentException"/>, <see cref="FormatException"/>, which
    ///     differ between Windows, Linux, and macOS) becomes a signature that is not decoded or not valid.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="signedBytes"/> is null.</exception>
    public static CmsSignatureContent Read(ReadOnlyMemory<byte> encoded, Func<byte[]> signedBytes)
    {
        ArgumentNullException.ThrowIfNull(signedBytes);

        // An exception of the caller's own callback (for example a damaged byte range) is not a platform failure
        Exception? callbackFailure = null;
        byte[] GuardedSignedBytes()
        {
            try
            {
                return signedBytes();
            }
            catch (Exception ex)
            {
                callbackFailure = ex;
                throw;
            }
        }

        try
        {
            return ReadCore(encoded, GuardedSignedBytes);
        }
        catch (Exception ex) when (callbackFailure is null && IsPlatformFailure(ex))
        {
            return Failed("The signature cannot be read: " + ex.Message);
        }
    }

    /// <summary>
    ///     Determines whether an exception is how the platform's cryptography reports malformed data. The platforms
    ///     differ: a damaged certificate in a signature is a <see cref="CryptographicException"/> (an ASN.1 error) when
    ///     it is loaded on Linux, and an <see cref="ArgumentException"/> when its extensions are read on Windows.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for the exceptions that malformed data can cause.</returns>
    internal static bool IsPlatformFailure(Exception exception) =>
        exception is CryptographicException or ArgumentException or FormatException;

    private static CmsSignatureContent ReadCore(ReadOnlyMemory<byte> encoded, Func<byte[]> signedBytes)
    {

        // Decode the structure: a SignedData with exactly one SignerInfo
        var cms = new SignedCms();
        try
        {
            cms.Decode(encoded.Span);
        }
        catch (CryptographicException ex)
        {
            return Failed("The signature contents are not a decodable CMS SignedData: " + ex.Message);
        }

        if (cms.SignerInfos.Count != 1)
        {
            return Failed($"The CMS signature has {cms.SignerInfos.Count} signers instead of exactly one.");
        }

        // A PDF signature signs the raw bytes, so the encapsulated content type and the signed contentType attribute
        // must both be id-data; anything else is not the PDF signature structure this reader verifies
        if (cms.ContentInfo.ContentType.Value != CmsObjectIdentifiers.Data)
        {
            return Failed($"The CMS encapsulated content type is {cms.ContentInfo.ContentType.Value}, not id-data.");
        }

        var signerInfo = cms.SignerInfos[0];
        if (signerInfo.SignedAttributes.Count > 0 &&
            !IsDataContentTypeAttribute(FindAttribute(signerInfo.SignedAttributes, CmsObjectIdentifiers.ContentType)))
        {
            return Failed("The CMS signed contentType attribute is missing, malformed, or not id-data.");
        }

        var certificates = cms.Certificates.Cast<X509Certificate2>().ToList().AsReadOnly();
        var signerCertificate = signerInfo.Certificate;
        var digestOid = signerInfo.DigestAlgorithm.Value;
        var isDigestSupported = PdfDigestAlgorithms.TryGetHashAlgorithmName(digestOid, out var hashName);

        // Compare the messageDigest attribute with the digest of the signed bytes
        var content = signedBytes();
        var messageDigest = FindAttribute(signerInfo.SignedAttributes, CmsObjectIdentifiers.MessageDigest) is { } digestValue
            ? ReadOctetString(digestValue)
            : null;
        var isDigestValid = isDigestSupported && messageDigest is not null &&
                            messageDigest.AsSpan().SequenceEqual(Hash(hashName, content));

        // Check the signature over the attributes and the digest, without any trust decision
        var isSignatureValid = false;
        if (isDigestSupported && signerCertificate is not null)
        {
            try
            {
                var detached = new SignedCms(new ContentInfo(content), detached: true);
                detached.Decode(encoded.Span);
                detached.SignerInfos[0].CheckSignature(verifySignatureOnly: true);
                isSignatureValid = true;
            }
            catch (Exception ex) when (IsPlatformFailure(ex))
            {
                // The Pkcs implementation reads the signer certificate while it checks the signature, and a
                // certificate with a damaged extension (for example an empty object identifier) makes it throw
                // ArgumentException instead of CryptographicException; both mean the signature cannot be verified
                isSignatureValid = false;
            }
        }

        // Without signed attributes the signature is computed over the content digest itself (RFC 5652 §5.4), so the
        // signature check is also the digest check
        if (signerInfo.SignedAttributes.Count == 0)
        {
            isDigestValid = isSignatureValid;
        }

        return new CmsSignatureContent
        {
            IsDecoded = true,
            SignerCertificate = signerCertificate,
            Certificates = certificates,
            DigestAlgorithmOid = digestOid,
            SignatureAlgorithmOid = signerInfo.SignatureAlgorithm.Value,
            IsDigestSupported = isDigestSupported,
            IsDigestWeak = hashName == HashAlgorithmName.SHA1,
            IsDigestValid = isDigestValid,
            IsSignatureValid = isSignatureValid,
            IsSigningCertificateBound = CheckSigningCertificate(signerInfo.SignedAttributes, signerCertificate),
            SigningTime = FindAttribute(signerInfo.SignedAttributes, CmsObjectIdentifiers.SigningTime) is { } time
                ? ReadTime(time)
                : null,
            SignatureValue = signerInfo.GetSignature(),
            TimestampToken = FindAttribute(signerInfo.UnsignedAttributes, CmsObjectIdentifiers.SignatureTimeStampToken)?.RawData,
        };
    }

    /// <summary>
    ///     Checks the ESS signing-certificate(-v2) attribute against the signer certificate.
    /// </summary>
    /// <param name="attributes">The signed attributes.</param>
    /// <param name="certificate">The signer certificate, or null.</param>
    /// <returns>True when the first ESSCertID matches, false when it does not or is malformed, null when absent.</returns>
    internal static bool? CheckSigningCertificate(CryptographicAttributeObjectCollection attributes, X509Certificate2? certificate)
    {
        var v2 = FindAttribute(attributes, CmsObjectIdentifiers.SigningCertificateV2);
        var v1 = FindAttribute(attributes, CmsObjectIdentifiers.SigningCertificate);
        if (v2 is null && v1 is null)
        {
            return null;
        }

        if (certificate is null)
        {
            return false;
        }

        try
        {
            // SigningCertificate(V2) ::= SEQUENCE { certs SEQUENCE OF ESSCertID(v2), ... }; the first names the signer
            var reader = new AsnReader((v2 ?? v1)!.RawData, AsnEncodingRules.BER);
            var certs = reader.ReadSequence().ReadSequence();
            var id = certs.ReadSequence();

            // ESSCertIDv2 may name its hash algorithm (default SHA-256); ESSCertID always uses SHA-1
            var hashName = v2 is null ? HashAlgorithmName.SHA1 : HashAlgorithmName.SHA256;
            if (v2 is not null && id.PeekTag().HasSameClassAndValue(Asn1Tag.Sequence))
            {
                var algorithm = id.ReadSequence().ReadObjectIdentifier();
                if (!PdfDigestAlgorithms.TryGetHashAlgorithmName(algorithm, out hashName))
                {
                    return false;
                }
            }

            var expected = id.ReadOctetString();
            return expected.AsSpan().SequenceEqual(Hash(hashName, certificate.RawData));
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Finds the first value of an attribute.
    /// </summary>
    /// <param name="attributes">The attributes.</param>
    /// <param name="oid">The attribute type.</param>
    /// <returns>The first value, or null.</returns>
    private static AsnEncodedData? FindAttribute(CryptographicAttributeObjectCollection attributes, string oid)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.Oid.Value == oid && attribute.Values.Count > 0)
            {
                return attribute.Values[0];
            }
        }

        return null;
    }

    /// <summary>
    ///     Checks that a contentType attribute value is exactly the id-data object identifier.
    /// </summary>
    /// <param name="value">The attribute value, or null when the attribute is absent.</param>
    /// <returns>True when the value is id-data.</returns>
    private static bool IsDataContentTypeAttribute(AsnEncodedData? value)
    {
        if (value is null)
        {
            return false;
        }

        try
        {
            var reader = new AsnReader(value.RawData, AsnEncodingRules.BER);
            var oid = reader.ReadObjectIdentifier();
            reader.ThrowIfNotEmpty();
            return oid == CmsObjectIdentifiers.Data;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Reads an OCTET STRING attribute value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The octets, or null when malformed.</returns>
    private static byte[]? ReadOctetString(AsnEncodedData value)
    {
        try
        {
            var reader = new AsnReader(value.RawData, AsnEncodingRules.BER);
            var octets = reader.ReadOctetString();
            reader.ThrowIfNotEmpty();
            return octets;
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Reads a signing-time value (UTCTime or GeneralizedTime).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The time, or null when malformed.</returns>
    private static DateTimeOffset? ReadTime(AsnEncodedData value)
    {
        try
        {
            var reader = new AsnReader(value.RawData, AsnEncodingRules.BER);
            return reader.PeekTag().HasSameClassAndValue(Asn1Tag.UtcTime)
                ? reader.ReadUtcTime()
                : reader.ReadGeneralizedTime();
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Computes a digest.
    /// </summary>
    /// <param name="name">The hash algorithm.</param>
    /// <param name="data">The data.</param>
    /// <returns>The digest.</returns>
    private static byte[] Hash(HashAlgorithmName name, byte[] data)
    {
        using var hash = IncrementalHash.CreateHash(name);
        hash.AppendData(data);
        return hash.GetHashAndReset();
    }

    /// <summary>
    ///     Creates the findings for a CMS that does not decode.
    /// </summary>
    /// <param name="problem">The problem description.</param>
    /// <returns>The findings.</returns>
    private static CmsSignatureContent Failed(string problem) => new() { IsDecoded = false, Problem = problem };
}
