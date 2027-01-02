namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The trust-related properties verification reports one summary check for, in
///     <see cref="PdfSignatureInfo.Checks"/>.
/// </summary>
public enum PdfVerificationCheckKind
{
    /// <summary>
    ///     The signer certificate chain validates under the caller's trust settings.
    /// </summary>
    Chain = 0,

    /// <summary>
    ///     Revocation of the signer certificate chain was checked, in the mode stated by
    ///     <see cref="PdfSignatureVerification.RevocationMode"/>.
    /// </summary>
    Revocation,

    /// <summary>
    ///     The signature timestamp or document timestamp is valid, consistent with the claimed signing time, and its
    ///     authority chain validates.
    /// </summary>
    Timestamp,

    /// <summary>
    ///     The signature covers the whole file.
    /// </summary>
    Coverage,
}
