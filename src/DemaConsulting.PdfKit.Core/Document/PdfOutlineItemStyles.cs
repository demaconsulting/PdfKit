namespace DemaConsulting.PdfKit;

/// <summary>
///     The text style of an outline item (<c>/F</c>, ISO 32000-2 §12.3.3, Table 153).
/// </summary>
/// <remarks>
///     Bits the standard does not define are dropped.
/// </remarks>
[Flags]
public enum PdfOutlineItemStyles
{
    /// <summary>
    ///     Plain text (also the value when <c>/F</c> is missing or not an integer).
    /// </summary>
    None = 0,

    /// <summary>
    ///     The title is shown in italics (bit 1).
    /// </summary>
    Italic = 1,

    /// <summary>
    ///     The title is shown in bold (bit 2).
    /// </summary>
    Bold = 2,
}
