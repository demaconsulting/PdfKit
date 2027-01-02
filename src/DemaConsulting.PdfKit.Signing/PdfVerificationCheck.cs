namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     One line of the checked/not-checked summary of a signature.
/// </summary>
/// <remarks>
///     Immutable and thread-safe. Applications act on <see cref="Kind"/> and <see cref="Result"/>; the
///     <see cref="Message"/> is text for people and may change between versions.
/// </remarks>
/// <param name="Kind">The property the check is about.</param>
/// <param name="Result">Whether the check passed, failed, was inconclusive, or was not made.</param>
/// <param name="Message">A description for people.</param>
public sealed record PdfVerificationCheck(PdfVerificationCheckKind Kind, PdfCheckResult Result, string Message);
