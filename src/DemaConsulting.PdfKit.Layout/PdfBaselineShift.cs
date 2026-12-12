namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Whether a word is set as a superscript or subscript relative to the line it belongs to.
/// </summary>
/// <remarks>
///     Layout analysis classifies a word as a script when it is clearly smaller than the line's dominant text and
///     clearly raised or lowered from that text's baseline (see <see cref="PdfLineOptions.ScriptMaxSizeRatio"/> and
///     <see cref="PdfLineOptions.ScriptMinShiftRatio"/>). The value is a layout observation, not part of the PDF file:
///     it is read from the letter positions, so it covers tagged and untagged pages alike. The enumeration is open to
///     new members; do not depend on the numeric values.
/// </remarks>
public enum PdfBaselineShift
{
    /// <summary>
    ///     The word sits on the baseline of its line, or no classification applies (it is not clearly smaller, not
    ///     clearly shifted, or its line has no reference text).
    /// </summary>
    None = 0,

    /// <summary>
    ///     The word is smaller than the line's text and raised above its baseline (a footnote marker, an exponent, an
    ///     ordinal suffix).
    /// </summary>
    Superscript = 1,

    /// <summary>
    ///     The word is smaller than the line's text and lowered below its baseline (a chemical index, a subscript
    ///     in a formula).
    /// </summary>
    Subscript = 2,
}
