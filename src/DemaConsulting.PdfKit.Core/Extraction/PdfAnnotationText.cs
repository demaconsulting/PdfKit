namespace DemaConsulting.PdfKit;

/// <summary>
///     The text of one annotation of a page, found by <see cref="PdfTextExtractor"/> when
///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> selects the annotation's kind.
/// </summary>
/// <remarks>
///     <para>
///         One entry per annotation that gave text, in the order of the page's <c>/Annots</c> array
///         (<see cref="PdfPageText.AnnotationTexts"/>). <see cref="Source"/> says whether the text was drawn by the
///         annotation's appearance stream (its letters are in <see cref="PdfPageText.Letters"/>, tagged with
///         <see cref="PdfLetter.SourceAnnotation"/>) or is the value of the widget's form field.
///     </para>
///     <para>
///         Instances are created only by the library. Immutable and thread-safe; the annotation and field they refer
///         to belong to the document.
///     </para>
/// </remarks>
public sealed class PdfAnnotationText
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAnnotationText"/> class.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="fieldName">The full name of the widget's field, or null.</param>
    /// <param name="field">The widget's field, or null.</param>
    /// <param name="text">The text.</param>
    /// <param name="source">Where the text comes from.</param>
    internal PdfAnnotationText(PdfAnnotation annotation, string? fieldName, PdfFormField? field, string text, PdfAnnotationTextSource source)
    {
        Annotation = annotation;
        FieldName = fieldName;
        Field = field;
        Text = text;
        Source = source;
    }

    /// <summary>
    ///     Gets the annotation the text belongs to.
    /// </summary>
    public PdfAnnotation Annotation { get; }

    /// <summary>
    ///     Gets the zero-based position of the annotation in the page's <c>/Annots</c> array
    ///     (<see cref="PdfAnnotation.Index"/>); it is also <see cref="PdfLetter.SourceAnnotationIndex"/> of the letters
    ///     the annotation's appearance drew.
    /// </summary>
    public int AnnotationIndex => Annotation.Index;

    /// <summary>
    ///     Gets the full name of the form field of a widget annotation (<see cref="PdfFormField.FullName"/>); null for
    ///     other annotations and for widgets the document's form does not list.
    /// </summary>
    public string? FieldName { get; }

    /// <summary>
    ///     Gets the form field of a widget annotation; null when <see cref="FieldName"/> is null.
    /// </summary>
    public PdfFormField? Field { get; }

    /// <summary>
    ///     Gets the text of the annotation: the text of its appearance's letters, or the field's value as text (the
    ///     display texts of the selected options of a choice field, joined with a comma and a space). Never empty.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets where the text comes from.
    /// </summary>
    public PdfAnnotationTextSource Source { get; }

    /// <summary>
    ///     Gets the annotation rectangle (<see cref="PdfAnnotation.Rectangle"/>) in page space.
    /// </summary>
    public PdfRectangle Rectangle => Annotation.Rectangle;

    /// <summary>
    ///     Gets the annotation rectangle in the page's display space (<see cref="PdfAnnotation.DisplayRectangle"/>).
    /// </summary>
    public PdfDisplayRectangle DisplayRectangle => Annotation.DisplayRectangle;

    /// <summary>
    ///     Describes the annotation text, for diagnostics.
    /// </summary>
    /// <returns>The field name (when there is one) and the text.</returns>
    public override string ToString() => FieldName is null ? Text : $"{FieldName}: {Text}";
}
