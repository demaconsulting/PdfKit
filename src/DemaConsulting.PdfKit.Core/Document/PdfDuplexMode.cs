namespace DemaConsulting.PdfKit;

/// <summary>
///     The paper-handling option a viewer's print dialog starts with, as the <c>/Duplex</c> viewer preference records
///     it (ISO 32000-2 §12.2, PDF 1.7).
/// </summary>
/// <remarks>
///     <see cref="PdfViewerPreferences.Duplex"/> is <see langword="null"/> when the document does not say; the
///     specification gives no default, the print dialog's own setting applies.
/// </remarks>
public enum PdfDuplexMode
{
    /// <summary>Print single-sided (<c>/Simplex</c>).</summary>
    Simplex,

    /// <summary>Print double-sided, flipping on the short edge of the sheet (<c>/DuplexFlipShortEdge</c>).</summary>
    DuplexFlipShortEdge,

    /// <summary>Print double-sided, flipping on the long edge of the sheet (<c>/DuplexFlipLongEdge</c>).</summary>
    DuplexFlipLongEdge,
}
