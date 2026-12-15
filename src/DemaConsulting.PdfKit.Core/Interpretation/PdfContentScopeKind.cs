namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of content a <see cref="PdfContentInterpreter"/> runs: the source of the operations a
///     <see cref="PdfContentScope"/> holds.
/// </summary>
public enum PdfContentScopeKind
{
    /// <summary>
    ///     The content of a page: all its content streams joined, as <see cref="PdfPage.GetContentOperations(long?)"/>
    ///     returns them.
    /// </summary>
    Page,

    /// <summary>
    ///     The content of a form XObject, run by a <c>Do</c> operator or directly.
    /// </summary>
    Form,

    /// <summary>
    ///     The glyph procedure of a Type 3 font, run when the glyph is shown.
    /// </summary>
    Type3Glyph,

    /// <summary>
    ///     A list of operations the caller supplied.
    /// </summary>
    Operations,
}
