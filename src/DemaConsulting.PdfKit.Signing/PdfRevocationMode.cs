namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     How revocation of the certificates in a chain is checked during verification.
/// </summary>
/// <remarks>
///     <para>
///         Revocation is checked by the platform's certificate chain engine, which can read revocation data only from
///         the certificate's own distribution points (CRL, OCSP) and from the platform's cache of what it fetched
///         earlier. PdfKit does not evaluate revocation data embedded in the PDF (the <c>/DSS</c> dictionary or CMS
///         revocation attributes); that is not part of this version. Values are only ever appended.
///     </para>
///     <para>
///         <b>Revocation that cannot be determined is never treated as good:</b> unless
///         <see cref="PdfVerificationOptions.AcceptUnknownRevocation"/> is set, a chain whose revocation status is
///         unknown is not valid, and a revoked certificate always invalidates the chain.
///     </para>
/// </remarks>
public enum PdfRevocationMode
{
    /// <summary>
    ///     Revocation is not checked; the result says so (<see cref="PdfCheckResult.NotChecked"/>). Nothing is read from
    ///     the network for it.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Only revocation data already on this machine (the platform's cache of earlier CRL and OCSP answers) is
    ///     used, and the network is never touched. When no such data exists the revocation status is unknown, which
    ///     fails closed. The PDF's embedded revocation data is not consulted.
    /// </summary>
    Offline = 1,

    /// <summary>
    ///     The platform may fetch CRLs and OCSP responses from the network locations named in the certificates. This is
    ///     the only mode that can cause network traffic during verification and is an explicit opt-in.
    /// </summary>
    Online = 2,
}
