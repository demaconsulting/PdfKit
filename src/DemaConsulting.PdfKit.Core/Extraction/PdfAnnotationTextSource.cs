namespace DemaConsulting.PdfKit;

/// <summary>
///     Where the text of a <see cref="PdfAnnotationText"/> comes from.
/// </summary>
public enum PdfAnnotationTextSource
{
    /// <summary>
    ///     The text drawn by the annotation's appearance stream; the letters are in <see cref="PdfPageText.Letters"/>,
    ///     tagged with <see cref="PdfLetter.SourceAnnotation"/>.
    /// </summary>
    Appearance = 0,

    /// <summary>
    ///     The value of the widget's form field, read with <see cref="PdfDocument.Form"/>, because the widget has no
    ///     usable appearance or the form says its appearance is stale (<see cref="PdfForm.NeedAppearances"/>). No
    ///     letters are extracted for it: there is no glyph geometry to report.
    /// </summary>
    FormValue = 1,
}
