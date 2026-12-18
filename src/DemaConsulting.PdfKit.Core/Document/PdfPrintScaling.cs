namespace DemaConsulting.PdfKit;

/// <summary>
///     The page scaling a viewer's print dialog starts with, as the <c>/PrintScaling</c> viewer preference records it
///     (ISO 32000-2 §12.2, PDF 1.6).
/// </summary>
/// <remarks>
///     <see cref="PdfViewerPreferences.PrintScaling"/> is <see langword="null"/> when the document does not say; the
///     specification's default is <see cref="AppDefault"/>.
/// </remarks>
public enum PdfPrintScaling
{
    /// <summary>The viewer's default page scaling (<c>/AppDefault</c>).</summary>
    AppDefault,

    /// <summary>No page scaling (<c>/None</c>).</summary>
    None,
}
