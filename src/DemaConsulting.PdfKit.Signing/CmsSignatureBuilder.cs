using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     A CMS signature built for a PDF signature: its DER encoding and the time of its signature timestamp.
/// </summary>
/// <param name="Encoded">The DER-encoded ContentInfo of the SignedData.</param>
/// <param name="TimestampTime">The time certified by the embedded signature timestamp, or null when there is none.</param>
internal sealed record CmsSignature(byte[] Encoded, DateTimeOffset? TimestampTime);

/// <summary>
///     Builds the detached CMS SignedData of a PDF signature around a signature value obtained asynchronously from an
///     <see cref="IPdfSigner"/>.
/// </summary>
/// <remarks>
///     <para>
///         <c>CmsSigner</c> of System.Security.Cryptography.Pkcs calls the private key synchronously, which would force
///         a remote signer (Azure Key Vault, an HSM service) into blocking on asynchronous work. The SignedData is
///         therefore assembled here with <see cref="AsnWriter"/> (RFC 5652): the signed attributes (content type,
///         message digest of the signed PDF bytes, signing-certificate-v2 binding the signer certificate, and the
///         signing time for <c>adbe.pkcs7.detached</c> only, since PAdES baseline signatures carry the time in
///         <c>/M</c>) are DER-encoded as a SET OF, digested, signed by the awaited signer, and wrapped with the
///         certificates and algorithm identifiers.
///     </para>
///     <para>
///         The returned signature value is verified with the certificate's public key before it is used, ECDSA
///         values are converted from IEEE P1363 to DER, and the finished structure is decoded with
///         <see cref="SignedCms"/> as a self-check. A signature timestamp (PAdES B-T) is requested over the
///         signature value and added as the unsigned attribute id-aa-signatureTimeStampToken after it is checked.
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CmsSignatureBuilder
{
    /// <summary>
    ///     The bytes of the SignedData that do not depend on certificates, attributes, or the signature value.
    /// </summary>
    private const int FixedOverhead = 400;

    /// <summary>
    ///     The bytes of the signed attributes besides the digests, issuer name, and serial number.
    /// </summary>
    private const int AttributeOverhead = 150;

    /// <summary>
    ///     The bytes of the unsigned attribute that wraps a timestamp token.
    /// </summary>
    private const int TimestampAttributeOverhead = 32;

    /// <summary>
    ///     Estimates the encoded size of the CMS signature an <see cref="IPdfSigner"/> will produce.
    /// </summary>
    /// <remarks>
    ///     The sum of a fixed overhead, the embedded certificates, the signed attributes, the largest signature value
    ///     of the key, and the timestamp token reservation. The document signer adds its margin on top.
    /// </remarks>
    /// <param name="signer">The signer; must not be null.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <param name="timestampTokenSize">The bytes reserved for a signature timestamp token, or 0 for none.</param>
    /// <returns>The estimated size in bytes.</returns>
    public static int EstimateSize(IPdfSigner signer, PdfDigestAlgorithm digestAlgorithm, int timestampTokenSize)
    {
        ArgumentNullException.ThrowIfNull(signer);
        var certificate = signer.Certificate;
        var size = (long)FixedOverhead + certificate.RawData.Length + signer.CertificateChain.Sum(item => (long)item.RawData.Length);
        size += AttributeOverhead + (2 * digestAlgorithm.ToLength()) + certificate.IssuerName.RawData.Length +
                certificate.SerialNumberBytes.Length;
        size += MaxSignatureSize(certificate);
        if (timestampTokenSize > 0)
        {
            size += timestampTokenSize + TimestampAttributeOverhead;
        }

        return (int)Math.Min(size, int.MaxValue);
    }

    /// <summary>
    ///     Builds the CMS signature over the digest of the signed PDF bytes.
    /// </summary>
    /// <param name="signer">The signer; must not be null.</param>
    /// <param name="digestAlgorithm">The digest algorithm of the signature.</param>
    /// <param name="contentDigest">The digest of the signed PDF bytes (the ByteRange data).</param>
    /// <param name="signingTime">The signing time to record as a signed attribute, or null to record none (PAdES).</param>
    /// <param name="timestampClient">The authority of a signature timestamp, or null for none.</param>
    /// <param name="cancellationToken">Cancels the signer and the timestamp request.</param>
    /// <returns>The encoded signature and its timestamp time.</returns>
    /// <exception cref="PdfSigningException">
    ///     Thrown when the signer returns a value that is malformed or does not verify with the certificate's public key,
    ///     the certificate key is unsupported, the timestamp token is invalid, or the result does not decode.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public static async Task<CmsSignature> BuildAsync(
        IPdfSigner signer,
        PdfDigestAlgorithm digestAlgorithm,
        ReadOnlyMemory<byte> contentDigest,
        DateTimeOffset? signingTime,
        IPdfTimestampClient? timestampClient,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(signer);
        var certificate = signer.Certificate;

        // Digest the DER SET OF signed attributes and have the signer sign that digest
        var signedAttributes = EncodeSignedAttributes(certificate, contentDigest.Span, signingTime);
        var attributesDigest = digestAlgorithm.Hash(signedAttributes);
        var value = await signer.SignHashAsync(attributesDigest, digestAlgorithm, cancellationToken).ConfigureAwait(false)
                    ?? throw new PdfSigningException("The signer returned no signature value.");

        // Normalize and verify the value with the certificate's public key before it is embedded
        var signature = NormalizeSignature(certificate, signer.SignatureAlgorithm, digestAlgorithm, attributesDigest, value);

        // A signature timestamp certifies the signature value; it is checked before it is embedded
        byte[]? token = null;
        DateTimeOffset? timestampTime = null;
        if (timestampClient is not null)
        {
            var signatureDigest = digestAlgorithm.Hash(signature);

            // The token must be for the digest that was requested, with the requested algorithm: a token of another
            // algorithm (SHA-1 for example) has no digest to be compared with and is refused
            var check = await RequestTimestampAsync(
                timestampClient, signatureDigest, digestAlgorithm, "the signature", cancellationToken).ConfigureAwait(false);
            token = check.Encoded;
            timestampTime = check.Time;
        }

        // Assemble the SignedData and decode it as a self-check
        var encoded = EncodeSignedData(signer, digestAlgorithm, signedAttributes, signature, token);
        try
        {
            new SignedCms().Decode(encoded);
        }
        catch (CryptographicException ex)
        {
            throw new PdfSigningException("The CMS signature could not be decoded after it was built.", ex);
        }

        return new CmsSignature(encoded, timestampTime);
    }

    /// <summary>
    ///     Requests a timestamp token from an authority and checks it against the digest that was requested.
    /// </summary>
    /// <remarks>
    ///     Every failure of the authority is raised as a <see cref="PdfTimestampException"/> with the cause as its inner
    ///     exception, so that a caller handles one type; cancellation through <paramref name="cancellationToken"/> is
    ///     the exception, because it is the caller's own request.
    /// </remarks>
    /// <param name="client">The authority.</param>
    /// <param name="digest">The digest to timestamp.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="digest"/>.</param>
    /// <param name="subject">What the token must cover, for the message ("the signature" or "the document").</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The checked token, which is decoded, covers the digest, and verifies.</returns>
    /// <exception cref="PdfTimestampException">Thrown when the authority fails or the token is unusable.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public static async Task<TimestampTokenCheck> RequestTimestampAsync(
        IPdfTimestampClient client,
        byte[] digest,
        PdfDigestAlgorithm digestAlgorithm,
        string subject,
        CancellationToken cancellationToken)
    {
        byte[]? received;
        try
        {
            received = await client.GetTimestampTokenAsync(digest, digestAlgorithm, cancellationToken).ConfigureAwait(false);
        }
        catch (PdfTimestampException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A timeout of the client or its HTTP stack is not a cancellation by the caller
            throw new PdfTimestampException("The request to the time-stamping authority timed out: " + ex.Message, ex)
            {
                Kind = PdfTimestampFailureKind.TimedOut,
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PdfTimestampException("The time-stamping authority failed: " + ex.Message, ex)
            {
                Kind = ex is HttpRequestException ? PdfTimestampFailureKind.Unreachable : PdfTimestampFailureKind.Other,
            };
        }

        var check = TimestampToken.Check(
            received ?? [],
            name => name == digestAlgorithm.ToHashAlgorithmName() ? digest : []);
        if (!check.IsDecoded || !check.IsImprintValid || !check.IsSignatureValid || check.Time is null)
        {
            throw new PdfTimestampException(
                $"The time-stamping authority returned a token that is malformed, does not cover {subject} with the requested digest algorithm, or does not verify.")
            {
                Kind = PdfTimestampFailureKind.InvalidToken,
            };
        }

        return check;
    }

    /// <summary>
    ///     Encodes the signed attributes as a DER SET OF, the form that is digested and signed (RFC 5652 §5.4).
    /// </summary>
    /// <param name="certificate">The signer certificate, bound by the signing-certificate-v2 attribute.</param>
    /// <param name="contentDigest">The digest of the signed content.</param>
    /// <param name="signingTime">The signing time attribute value, or null for none.</param>
    /// <returns>The DER encoding with the universal SET tag.</returns>
    internal static byte[] EncodeSignedAttributes(
        X509Certificate2 certificate,
        ReadOnlySpan<byte> contentDigest,
        DateTimeOffset? signingTime)
    {
        // A DER SET OF is sorted when it is closed, so the attributes may be written in any order
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSetOf())
        {
            // contentType: the signed content is PDF bytes (id-data)
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(CmsObjectIdentifiers.ContentType);
                using (writer.PushSetOf())
                {
                    writer.WriteObjectIdentifier(CmsObjectIdentifiers.Data);
                }
            }

            // messageDigest: the digest of the ByteRange data
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(CmsObjectIdentifiers.MessageDigest);
                using (writer.PushSetOf())
                {
                    writer.WriteOctetString(contentDigest);
                }
            }

            // signing-certificate-v2 (RFC 5035): binds the signer certificate so it cannot be substituted
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(CmsObjectIdentifiers.SigningCertificateV2);
                using (writer.PushSetOf())
                {
                    WriteSigningCertificateV2(writer, certificate);
                }
            }

            // signingTime: only for adbe.pkcs7.detached; PAdES baseline signatures forbid it
            if (signingTime is { } time)
            {
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(CmsObjectIdentifiers.SigningTime);
                    using (writer.PushSetOf())
                    {
                        // RFC 5652 §11.3: UTCTime for 1950 to 2049, GeneralizedTime otherwise
                        var utc = time.ToUniversalTime();
                        if (utc.Year is >= 1950 and < 2050)
                        {
                            writer.WriteUtcTime(utc);
                        }
                        else
                        {
                            writer.WriteGeneralizedTime(utc, omitFractionalSeconds: true);
                        }
                    }
                }
            }
        }

        return writer.Encode();
    }

    /// <summary>
    ///     Converts a signature value to the form embedded in the SignerInfo and checks it with the certificate's public
    ///     key.
    /// </summary>
    /// <remarks>
    ///     An ECDSA value may be the IEEE P1363 form (r and s, each one coordinate long) or a DER Ecdsa-Sig-Value. A DER
    ///     value can be exactly two coordinates long too, so the length alone does not decide: a complete DER value is
    ///     tried first, then, for a value of two coordinates, the P1363 reading converted to DER; the first that
    ///     verifies is used. RSA values are used as given.
    /// </remarks>
    /// <param name="certificate">The signer certificate, whose key verifies the value and gives the coordinate length.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <param name="hash">The signed digest.</param>
    /// <param name="value">The value from the signer.</param>
    /// <returns>The verified value as embedded in the SignerInfo (DER for ECDSA).</returns>
    /// <exception cref="PdfSigningException">
    ///     Thrown when an ECDSA value is neither P1363 nor DER, or no reading of the value verifies.
    /// </exception>
    internal static byte[] NormalizeSignature(
        X509Certificate2 certificate,
        PdfSignatureAlgorithm algorithm,
        PdfDigestAlgorithm digestAlgorithm,
        byte[] hash,
        byte[] value)
    {
        if (algorithm != PdfSignatureAlgorithm.Ecdsa)
        {
            return VerifySignature(certificate, algorithm, digestAlgorithm, hash, value) ? value : throw NotVerified();
        }

        int coordinate;
        using (var key = certificate.GetECDsaPublicKey() ?? throw new PdfSigningException("The signer certificate has no ECDSA key."))
        {
            coordinate = (key.KeySize + 7) / 8;
        }

        // A complete DER Ecdsa-Sig-Value that verifies is used as given
        var isDer = IsDerEcdsaValue(value);
        if (isDer && VerifySignature(certificate, algorithm, digestAlgorithm, hash, value))
        {
            return value;
        }

        // The IEEE P1363 form is r and s, each exactly one coordinate long
        if (value.Length == 2 * coordinate)
        {
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteIntegerUnsigned(TrimLeadingZeros(value.AsSpan(0, coordinate)));
                writer.WriteIntegerUnsigned(TrimLeadingZeros(value.AsSpan(coordinate)));
            }

            var converted = writer.Encode();
            return VerifySignature(certificate, algorithm, digestAlgorithm, hash, converted) ? converted : throw NotVerified();
        }

        throw isDer
            ? NotVerified()
            : new PdfSigningException("The signer returned an ECDSA signature value that is neither IEEE P1363 nor DER.");
    }

    /// <summary>
    ///     Determines whether a value is exactly one DER Ecdsa-Sig-Value: a SEQUENCE of two INTEGERs and nothing else.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    private static bool IsDerEcdsaValue(byte[] value)
    {
        try
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var sequence = reader.ReadSequence();
            sequence.ReadInteger();
            sequence.ReadInteger();
            sequence.ThrowIfNotEmpty();
            reader.ThrowIfNotEmpty();
            return true;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Creates the exception for a signature value that does not verify.
    /// </summary>
    /// <returns>The exception.</returns>
    private static PdfSigningException NotVerified() =>
        new("The signer returned a signature value that does not verify with the signer certificate's public key.");

    /// <summary>
    ///     Removes the leading zero bytes of an unsigned big-endian integer, keeping at least one byte, because DER
    ///     integers are minimal.
    /// </summary>
    /// <param name="value">The integer bytes.</param>
    /// <returns>The minimal bytes.</returns>
    private static ReadOnlySpan<byte> TrimLeadingZeros(ReadOnlySpan<byte> value)
    {
        var start = 0;
        while (start < value.Length - 1 && value[start] == 0)
        {
            start++;
        }

        return value[start..];
    }

    /// <summary>
    ///     Verifies a signature value over a digest with the certificate's public key.
    /// </summary>
    /// <param name="certificate">The signer certificate.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <param name="hash">The signed digest.</param>
    /// <param name="signature">The value as embedded (DER for ECDSA).</param>
    /// <returns><see langword="true"/> when the value verifies.</returns>
    internal static bool VerifySignature(
        X509Certificate2 certificate,
        PdfSignatureAlgorithm algorithm,
        PdfDigestAlgorithm digestAlgorithm,
        byte[] hash,
        byte[] signature)
    {
        try
        {
            if (algorithm == PdfSignatureAlgorithm.Ecdsa)
            {
                using var ecdsa = certificate.GetECDsaPublicKey();
                return ecdsa is not null && ecdsa.VerifyHash(hash, signature, DSASignatureFormat.Rfc3279DerSequence);
            }

            using var rsa = certificate.GetRSAPublicKey();
            var padding = algorithm == PdfSignatureAlgorithm.RsaPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
            return rsa is not null && rsa.VerifyHash(hash, signature, digestAlgorithm.ToHashAlgorithmName(), padding);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Returns the largest signature value the certificate's key produces, in bytes.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The modulus length for RSA, the DER ECDSA maximum for EC keys.</returns>
    private static int MaxSignatureSize(X509Certificate2 certificate)
    {
        using (var rsa = certificate.GetRSAPublicKey())
        {
            if (rsa is not null)
            {
                return (rsa.KeySize + 7) / 8;
            }
        }

        // DER Ecdsa-Sig-Value: two integers of up to one coordinate plus a sign byte, with headers
        using var ecdsa = certificate.GetECDsaPublicKey();
        return ecdsa is null ? 1024 : (2 * ((ecdsa.KeySize + 7) / 8)) + 9;
    }

    /// <summary>
    ///     Writes the SigningCertificateV2 value of the signer certificate (RFC 5035 §3).
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="certificate">The certificate.</param>
    private static void WriteSigningCertificateV2(AsnWriter writer, X509Certificate2 certificate)
    {
        // SigningCertificateV2 ::= SEQUENCE { certs SEQUENCE OF ESSCertIDv2 }
        using (writer.PushSequence())
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            // ESSCertIDv2: the hash algorithm defaults to SHA-256 and is therefore omitted
            writer.WriteOctetString(SHA256.HashData(certificate.RawData));

            // IssuerSerial ::= SEQUENCE { issuer GeneralNames, serialNumber INTEGER }; directoryName is [4]
            using (writer.PushSequence())
            {
                using (writer.PushSequence())
                using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 4)))
                {
                    writer.WriteEncodedValue(certificate.IssuerName.RawData);
                }

                writer.WriteInteger(SerialNumber(certificate));
            }
        }
    }

    /// <summary>
    ///     Encodes the ContentInfo of the detached SignedData (RFC 5652 §5.1).
    /// </summary>
    /// <param name="signer">The signer, for the certificates and algorithm.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <param name="signedAttributes">The DER SET OF signed attributes.</param>
    /// <param name="signature">The signature value.</param>
    /// <param name="timestampToken">The DER signature timestamp token, or null.</param>
    /// <returns>The DER encoding.</returns>
    private static byte[] EncodeSignedData(
        IPdfSigner signer,
        PdfDigestAlgorithm digestAlgorithm,
        byte[] signedAttributes,
        byte[] signature,
        byte[]? timestampToken)
    {
        var certificate = signer.Certificate;
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(CmsObjectIdentifiers.SignedData);
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
            using (writer.PushSequence())
            {
                // version 1, the digest algorithm, and detached id-data content
                writer.WriteInteger(1);
                using (writer.PushSetOf())
                {
                    WriteAlgorithm(writer, digestAlgorithm.ToOid(), writeNull: false);
                }

                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(CmsObjectIdentifiers.Data);
                }

                // certificates [0] IMPLICIT: the signer certificate and its chain, each once
                using (writer.PushSetOf(new Asn1Tag(TagClass.ContextSpecific, 0)))
                {
                    var distinct = signer.CertificateChain
                        .Prepend(certificate)
                        .DistinctBy(item => Convert.ToHexString(item.RawData), StringComparer.Ordinal);
                    foreach (var item in distinct)
                    {
                        writer.WriteEncodedValue(item.RawData);
                    }
                }

                // signerInfos: the one SignerInfo
                using (writer.PushSetOf())
                {
                    WriteSignerInfo(writer, signer, digestAlgorithm, signedAttributes, signature, timestampToken);
                }
            }
        }

        return writer.Encode();
    }

    /// <summary>
    ///     Writes the SignerInfo (RFC 5652 §5.3), identifying the signer by issuer and serial number.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="signer">The signer.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <param name="signedAttributes">The DER SET OF signed attributes.</param>
    /// <param name="signature">The signature value.</param>
    /// <param name="timestampToken">The DER signature timestamp token, or null.</param>
    private static void WriteSignerInfo(
        AsnWriter writer,
        IPdfSigner signer,
        PdfDigestAlgorithm digestAlgorithm,
        byte[] signedAttributes,
        byte[] signature,
        byte[]? timestampToken)
    {
        var certificate = signer.Certificate;
        using (writer.PushSequence())
        {
            writer.WriteInteger(1);
            using (writer.PushSequence())
            {
                writer.WriteEncodedValue(certificate.IssuerName.RawData);
                writer.WriteInteger(SerialNumber(certificate));
            }

            WriteAlgorithm(writer, digestAlgorithm.ToOid(), writeNull: false);

            // signedAttrs [0] IMPLICIT: the signed SET OF with its tag replaced (same length encoding)
            var tagged = (byte[])signedAttributes.Clone();
            tagged[0] = 0xA0;
            writer.WriteEncodedValue(tagged);

            WriteSignatureAlgorithm(writer, signer.SignatureAlgorithm, digestAlgorithm);
            writer.WriteOctetString(signature);

            // unsignedAttrs [1] IMPLICIT: the signature timestamp token
            if (timestampToken is not null)
            {
                using (writer.PushSetOf(new Asn1Tag(TagClass.ContextSpecific, 1)))
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(CmsObjectIdentifiers.SignatureTimeStampToken);
                    using (writer.PushSetOf())
                    {
                        writer.WriteEncodedValue(timestampToken);
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Writes the signature algorithm identifier: rsaEncryption, RSASSA-PSS with its parameters, or ecdsa-with-SHAn.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    private static void WriteSignatureAlgorithm(AsnWriter writer, PdfSignatureAlgorithm algorithm, PdfDigestAlgorithm digestAlgorithm)
    {
        switch (algorithm)
        {
            case PdfSignatureAlgorithm.Ecdsa:
                WriteAlgorithm(
                    writer,
                    digestAlgorithm switch
                    {
                        PdfDigestAlgorithm.Sha384 => CmsObjectIdentifiers.EcdsaWithSha384,
                        PdfDigestAlgorithm.Sha512 => CmsObjectIdentifiers.EcdsaWithSha512,
                        _ => CmsObjectIdentifiers.EcdsaWithSha256,
                    },
                    writeNull: false);
                break;

            case PdfSignatureAlgorithm.RsaPss:
                // RSASSA-PSS-params (RFC 4055 §3.1): the hash, MGF1 with the same hash, and a salt of the hash length
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(CmsObjectIdentifiers.RsaPss);
                    using (writer.PushSequence())
                    {
                        using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
                        {
                            WriteAlgorithm(writer, digestAlgorithm.ToOid(), writeNull: true);
                        }

                        using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1)))
                        using (writer.PushSequence())
                        {
                            writer.WriteObjectIdentifier(CmsObjectIdentifiers.Mgf1);
                            WriteAlgorithm(writer, digestAlgorithm.ToOid(), writeNull: true);
                        }

                        using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 2)))
                        {
                            writer.WriteInteger(digestAlgorithm.ToLength());
                        }
                    }
                }

                break;

            default:
                WriteAlgorithm(writer, CmsObjectIdentifiers.RsaEncryption, writeNull: true);
                break;
        }
    }

    /// <summary>
    ///     Writes an AlgorithmIdentifier without parameters or with NULL parameters.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="oid">The algorithm object identifier.</param>
    /// <param name="writeNull">Whether to write NULL parameters.</param>
    private static void WriteAlgorithm(AsnWriter writer, string oid, bool writeNull)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(oid);
            if (writeNull)
            {
                writer.WriteNull();
            }
        }
    }

    /// <summary>
    ///     Gets the serial number of a certificate as an integer.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The serial number.</returns>
    private static BigInteger SerialNumber(X509Certificate2 certificate) =>
        new(certificate.SerialNumberBytes.Span, isUnsigned: false, isBigEndian: true);
}
