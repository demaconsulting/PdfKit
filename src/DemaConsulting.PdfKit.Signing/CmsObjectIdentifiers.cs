namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The object identifiers of the CMS, PKCS #9, ESS, and algorithm structures the signing library writes and
///     reads.
/// </summary>
/// <remarks>
///     Named constants keep the dotted numbers out of the algorithms and in one reviewed place, with the defining
///     specification of each. Thread-safe constants.
/// </remarks>
internal static class CmsObjectIdentifiers
{
    /// <summary>id-data (RFC 5652 §4): the content type of signed PDF bytes.</summary>
    public const string Data = "1.2.840.113549.1.7.1";

    /// <summary>id-signedData (RFC 5652 §5): the content type of a CMS SignedData.</summary>
    public const string SignedData = "1.2.840.113549.1.7.2";

    /// <summary>id-contentType signed attribute (RFC 5652 §11.1).</summary>
    public const string ContentType = "1.2.840.113549.1.9.3";

    /// <summary>id-messageDigest signed attribute (RFC 5652 §11.2).</summary>
    public const string MessageDigest = "1.2.840.113549.1.9.4";

    /// <summary>id-signingTime signed attribute (RFC 5652 §11.3); forbidden by PAdES baseline signatures.</summary>
    public const string SigningTime = "1.2.840.113549.1.9.5";

    /// <summary>id-aa-signingCertificate signed attribute (RFC 2634 §5.4, ESSCertID with SHA-1).</summary>
    public const string SigningCertificate = "1.2.840.113549.1.9.16.2.12";

    /// <summary>id-aa-signingCertificateV2 signed attribute (RFC 5035 §3, ESSCertIDv2).</summary>
    public const string SigningCertificateV2 = "1.2.840.113549.1.9.16.2.47";

    /// <summary>id-aa-signatureTimeStampToken unsigned attribute (RFC 3161 Appendix A).</summary>
    public const string SignatureTimeStampToken = "1.2.840.113549.1.9.16.2.14";

    /// <summary>id-ct-TSTInfo (RFC 3161 §2.4.2): the content type of a timestamp token.</summary>
    public const string TstInfo = "1.2.840.113549.1.9.16.1.4";

    /// <summary>id-kp-timeStamping (RFC 5280 §4.2.1.12): the extended key usage of a time-stamping authority certificate.</summary>
    public const string TimeStamping = "1.3.6.1.5.5.7.3.8";

    /// <summary>SHA-1 (RFC 3279); accepted when verifying only.</summary>
    public const string Sha1 = "1.3.14.3.2.26";

    /// <summary>SHA-256 (RFC 5754).</summary>
    public const string Sha256 = "2.16.840.1.101.3.4.2.1";

    /// <summary>SHA-384 (RFC 5754).</summary>
    public const string Sha384 = "2.16.840.1.101.3.4.2.2";

    /// <summary>SHA-512 (RFC 5754).</summary>
    public const string Sha512 = "2.16.840.1.101.3.4.2.3";

    /// <summary>rsaEncryption (RFC 8017), the CMS signature algorithm identifier of PKCS #1 v1.5 signatures.</summary>
    public const string RsaEncryption = "1.2.840.113549.1.1.1";

    /// <summary>id-RSASSA-PSS (RFC 4055 §3.1).</summary>
    public const string RsaPss = "1.2.840.113549.1.1.10";

    /// <summary>id-mgf1 (RFC 4055 §2.2).</summary>
    public const string Mgf1 = "1.2.840.113549.1.1.8";

    /// <summary>ecdsa-with-SHA256 (RFC 5758 §3.2).</summary>
    public const string EcdsaWithSha256 = "1.2.840.10045.4.3.2";

    /// <summary>ecdsa-with-SHA384 (RFC 5758 §3.2).</summary>
    public const string EcdsaWithSha384 = "1.2.840.10045.4.3.3";

    /// <summary>ecdsa-with-SHA512 (RFC 5758 §3.2).</summary>
    public const string EcdsaWithSha512 = "1.2.840.10045.4.3.4";
}
