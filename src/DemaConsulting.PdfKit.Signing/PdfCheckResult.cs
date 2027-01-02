namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The outcome of one verification check, as listed in <see cref="PdfSignatureInfo.Checks"/>.
/// </summary>
/// <remarks>
///     Values are only ever appended. A check that is <see cref="NotChecked"/> or <see cref="Inconclusive"/> is never
///     the same as one that <see cref="Passed"/>: an application that requires a property must require
///     <see cref="Passed"/>.
/// </remarks>
public enum PdfCheckResult
{
    /// <summary>
    ///     The check was not made (no chain policy, no timestamp present, or revocation checking off).
    /// </summary>
    NotChecked = 0,

    /// <summary>
    ///     The check was made and the property holds.
    /// </summary>
    Passed,

    /// <summary>
    ///     The check was made and the property does not hold.
    /// </summary>
    Failed,

    /// <summary>
    ///     The check was made but could not reach a verdict (for example revocation status that cannot be determined,
    ///     or a timestamp that is valid but has no policy to judge its authority).
    /// </summary>
    Inconclusive,
}
