namespace DemaConsulting.PdfKit;

/// <summary>
///     Which kinds of annotations <see cref="PdfTextExtractor"/> extracts the text of from their appearance streams.
/// </summary>
/// <remarks>
///     <para>
///         The text of annotations such as filled-in form fields, free text notes, and stamps is not in the page's
///         content: it is in the annotation's appearance stream (see <see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/>).
///         Extracting it is opt-in, with <see cref="PdfTextExtractionOptions.AnnotationAppearances"/>, so that the
///         default text of a page stays what <c>0.1.0-beta.1</c> returned. Combine the flags to choose the kinds;
///         <see cref="All"/> chooses every kind. Popup annotations, which only show the text of another annotation, are
///         never extracted.
///     </para>
/// </remarks>
[Flags]
public enum PdfAnnotationAppearanceKinds
{
    /// <summary>
    ///     No annotation: the page's own content only, as in <c>0.1.0-beta.1</c>. The default.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Widget annotations: the fields of an interactive form.
    /// </summary>
    Widgets = 1,

    /// <summary>
    ///     Free text annotations: text boxes and call-outs placed on the page.
    /// </summary>
    FreeText = 2,

    /// <summary>
    ///     Stamp annotations, such as a "Draft" or "Approved" stamp.
    /// </summary>
    Stamps = 4,

    /// <summary>
    ///     Every other annotation subtype that can have an appearance (notes, shapes, text markup, and so on), except
    ///     popups.
    /// </summary>
    Others = 8,

    /// <summary>
    ///     Every kind: <see cref="Widgets"/>, <see cref="FreeText"/>, <see cref="Stamps"/>, and <see cref="Others"/>.
    /// </summary>
    All = Widgets | FreeText | Stamps | Others,
}
