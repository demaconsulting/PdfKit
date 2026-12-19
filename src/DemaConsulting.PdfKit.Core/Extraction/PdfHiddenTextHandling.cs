namespace DemaConsulting.PdfKit;

/// <summary>
///     What text extraction and layout analysis do with hidden text: text with a definite reason (see
///     <see cref="PdfHiddenReasons"/> and <see cref="PdfHiddenReasons.Definite"/>).
/// </summary>
/// <remarks>
///     The default everywhere is <see cref="Include"/>, which keeps all text, as the extraction always did. Choose
///     <see cref="Exclude"/> (or <see cref="Mark"/> and review the issue) when the text feeds a program that must not be
///     misled by text a reader cannot see, such as a language model. Text whose visibility is only undetermined
///     (<see cref="PdfHiddenReasons.Undetermined"/>) is kept and flagged by all three: undetermined means PdfKit
///     cannot decide from the content alone; render the page to check.
/// </remarks>
public enum PdfHiddenTextHandling
{
    /// <summary>
    ///     Hidden text is extracted like any other. Letters carry their hidden flags and the page counts its hidden
    ///     glyphs, but no issue is reported; the text and letters are those of the page as drawn. The default.
    /// </summary>
    Include = 0,

    /// <summary>
    ///     Hidden text is extracted and flagged, and one <see cref="PdfIssueKind.HiddenText"/> warning per
    ///     page with hidden glyphs says how many there are and why (for example that the page has a text layer).
    /// </summary>
    Mark = 1,

    /// <summary>
    ///     Hidden text is not extracted: its letters are not recorded and its text is not in the page text or counted
    ///     against the text length limit. It is still counted, and the issue of <see cref="Mark"/> is reported.
    /// </summary>
    Exclude = 2,
}
