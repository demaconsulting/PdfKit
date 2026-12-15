namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The text of one annotation of a page, reported apart from the page's reading order: the text a widget,
///     free-text, stamp, or other annotation shows (<see cref="PdfLayoutPage.AnnotationTexts"/>).
/// </summary>
/// <remarks>
///     <para>
///         Reported only when <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> selects the annotation's kind (the
///         default selects none). The text comes from the annotation's normal appearance stream, whose letters carry
///         <see cref="PdfLetter.SourceAnnotation"/> and are grouped into <see cref="Words"/> by the same word and line
///         grouping as the body (<see cref="PdfLayoutOptions.Words"/> and <see cref="PdfLayoutOptions.Lines"/>), or,
///         for a widget without a usable or current appearance, from the value of its form field
///         (<see cref="Source"/> is <see cref="PdfAnnotationTextSource.FormValue"/> and there are no words).
///     </para>
///     <para>
///         The items are not part of <see cref="PdfLayoutPage.Items"/> or <see cref="PdfLayoutPage.Decorations"/>, and
///         their letters are in no block: what a form answer means depends on the form (a consumer wants to label it
///         with <see cref="FieldName"/>), so the layout reports where it is (<see cref="DisplayRectangle"/>) and what
///         it says, and leaves the placement in the text flow to the caller. Instances are created only by the library;
///         they are immutable, and the annotation they refer to belongs to the document.
///     </para>
/// </remarks>
public sealed class PdfLayoutAnnotationText
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutAnnotationText"/> class.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="fieldName">The full name of the widget's form field, or null.</param>
    /// <param name="source">Where the text comes from.</param>
    /// <param name="text">The text.</param>
    /// <param name="words">The words of the annotation's letters; empty for a form value.</param>
    internal PdfLayoutAnnotationText(
        PdfAnnotation annotation,
        string? fieldName,
        PdfAnnotationTextSource source,
        string text,
        IReadOnlyList<PdfLayoutWord> words)
    {
        Annotation = annotation;
        FieldName = fieldName;
        Source = source;
        Text = text;
        Words = words;
    }

    /// <summary>
    ///     Gets the annotation the text belongs to.
    /// </summary>
    public PdfAnnotation Annotation { get; }

    /// <summary>
    ///     Gets the zero-based position of the annotation in the page's <c>/Annots</c> array
    ///     (<see cref="PdfAnnotation.Index"/>).
    /// </summary>
    public int AnnotationIndex => Annotation.Index;

    /// <summary>
    ///     Gets the full name of the form field of a widget annotation (<see cref="PdfFormField.FullName"/>), or null
    ///     for other annotations and for widgets the document's form does not list.
    /// </summary>
    public string? FieldName { get; }

    /// <summary>
    ///     Gets where the text comes from: the annotation's appearance stream or the value of its form field.
    /// </summary>
    public PdfAnnotationTextSource Source { get; }

    /// <summary>
    ///     Gets the text of the annotation: the lines of its words joined with line feeds, or the field's value for a
    ///     form value. Never empty.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the words of the annotation's appearance in the order the lines were grouped; empty for a form value.
    /// </summary>
    public IReadOnlyList<PdfLayoutWord> Words { get; }

    /// <summary>
    ///     Gets the annotation rectangle (<see cref="PdfAnnotation.Rectangle"/>) in page space.
    /// </summary>
    public PdfRectangle Rectangle => Annotation.Rectangle;

    /// <summary>
    ///     Gets the annotation rectangle in the page's display space (<see cref="PdfAnnotation.DisplayRectangle"/>),
    ///     the space of <see cref="PdfLayoutItem.DisplayBounds"/>.
    /// </summary>
    public PdfDisplayRectangle DisplayRectangle => Annotation.DisplayRectangle;

    /// <summary>
    ///     Describes the annotation text, for diagnostics.
    /// </summary>
    /// <returns>The field name (when there is one) and the text.</returns>
    public override string ToString() => FieldName is null ? Text : $"{FieldName}: {Text}";
}
