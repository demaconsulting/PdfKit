namespace DemaConsulting.PdfKit;

/// <summary>
///     Which appearance of an annotation to select: the one for each interaction state of its appearance dictionary
///     (ISO 32000-2 §12.5.5).
/// </summary>
/// <remarks>
///     Passed to <see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/>. Static consumers such as text extraction
///     and printing want <see cref="Normal"/>, the appearance shown when the annotation is not being interacted with.
/// </remarks>
public enum PdfAppearanceKind
{
    /// <summary>
    ///     The normal appearance (<c>/AP /N</c>): what is shown when the pointer is not over or on the annotation.
    /// </summary>
    Normal = 0,

    /// <summary>
    ///     The rollover appearance (<c>/AP /R</c>): shown while the pointer is over the annotation. An annotation
    ///     without one shows its normal appearance.
    /// </summary>
    Rollover = 1,

    /// <summary>
    ///     The down appearance (<c>/AP /D</c>): shown while the mouse button is pressed on the annotation. An
    ///     annotation without one shows its normal appearance.
    /// </summary>
    Down = 2,
}
