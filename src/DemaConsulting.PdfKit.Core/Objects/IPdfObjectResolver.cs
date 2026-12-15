namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     Supplies indirect objects by identity and resolves references to the objects they point to.
/// </summary>
/// <remarks>
///     The object model never holds a back-pointer to its document, so code that needs to follow a
///     <see cref="PdfReference"/> (for example the typed accessors of <see cref="PdfDictionary"/> and
///     <see cref="PdfArray"/>) receives a resolver explicitly. A PDF document implements this interface (its
///     <see cref="PdfDocument.GetObject"/> and <see cref="PdfDocument.Resolve(PdfObject?)"/>), so pass the document to
///     <c>Get&lt;T&gt;</c>, <see cref="PdfStream.Decode"/>, and the other typed accessors. A caller can also implement it
///     over an in-memory table, for example to decode the streams of objects it built itself or to read objects from a
///     source other than a PDF file: an implementation returns <see cref="PdfNull.Instance"/> for an identity it does
///     not know, never <see langword="null"/>, and throws <see cref="PdfFormatException"/> from
///     <see cref="Resolve"/> when a reference chain loops. Implementations document their own thread safety.
/// </remarks>
public interface IPdfObjectResolver
{
    /// <summary>
    ///     Returns the indirect object with the given identity.
    /// </summary>
    /// <param name="id">The identity of the object.</param>
    /// <returns>
    ///     The object; never <see langword="null"/>. A missing or free object, or one whose generation does not
    ///     match, is returned as <see cref="PdfNull.Instance"/> (ISO 32000-2 §7.3.10). The result may itself
    ///     be a <see cref="PdfReference"/> when the file stores a reference as an indirect object.
    /// </returns>
    /// <exception cref="PdfException">Thrown by an implementation when the object cannot be read.</exception>
    PdfObject GetObject(PdfObjectId id);

    /// <summary>
    ///     Returns the direct object a value stands for, following references until a non-reference object
    ///     is reached.
    /// </summary>
    /// <param name="value">The value to resolve; may be <see langword="null"/>.</param>
    /// <returns>
    ///     <see cref="PdfNull.Instance"/> when <paramref name="value"/> is <see langword="null"/>; the value
    ///     itself when it is not a reference; otherwise the object at the end of the reference chain. Never
    ///     <see langword="null"/> and never a <see cref="PdfReference"/>.
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown when the references form a cycle.</exception>
    /// <exception cref="PdfException">Thrown by an implementation when an object cannot be read.</exception>
    PdfObject Resolve(PdfObject? value);
}
