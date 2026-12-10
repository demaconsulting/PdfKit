namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The encoding of a signature's CMS value (the <c>/SubFilter</c> of the signature dictionary).
/// </summary>
public enum PdfSubFilter
{
    /// <summary>
    ///     <c>ETSI.CAdES.detached</c>: a PAdES baseline signature (ETSI EN 319 142-1, level B-B, or B-T with a
    ///     signature timestamp). The CMS binds the signer certificate with the signing-certificate-v2 attribute and
    ///     carries no signing-time attribute; the signing time is <c>/M</c> (or the timestamp). The default, and the
    ///     form recognized under eIDAS.
    /// </summary>
    CadesDetached,

    /// <summary>
    ///     <c>adbe.pkcs7.detached</c>: the classic PDF signature encoding (ISO 32000-1), with the signing time also
    ///     as a CMS signed attribute; offered for compatibility with consumers that expect it.
    /// </summary>
    Pkcs7Detached,
}
