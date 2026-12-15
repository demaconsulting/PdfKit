using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One attribute object of a structure element (ISO 32000-2 §14.7.6): a dictionary of attributes that one owner
///     defines, such as the <c>/Table</c> attributes <c>/RowSpan</c> and <c>/Headers</c>.
/// </summary>
/// <remarks>
///     <para>
///         An element's attributes come from its own <c>/A</c> entry (a dictionary, a stream, or an array of them,
///         each optionally followed by a revision number) and from the attribute classes its <c>/C</c> entry names,
///         which the structure tree root's <c>/ClassMap</c> defines. <see cref="PdfStructureElement.Attributes"/> lists
///         them in that order: own attributes first, so they take precedence over class attributes when both define
///         the same key.
///     </para>
///     <para>
///         The owner (<c>/O</c>) says which standard or application defines the attributes: <c>/Layout</c>,
///         <c>/List</c>, <c>/PrintField</c>, <c>/Table</c>, <c>/Artifact</c>, <c>/UserProperties</c>, an external
///         standard such as <c>/HTML-4.01</c> or <c>/CSS-2.00</c>, or <c>/NSO</c> for attributes of a PDF 2.0
///         namespace.
///     </para>
///     <para>
///         Created by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>. The attributes of a class are shared by every element that
///         names the class. Immutable once read; the dictionary belongs to the document, and <see cref="Get"/> loads
///         objects from it, so the same thread-safety rules as for <see cref="PdfDocument"/> apply.
///     </para>
/// </remarks>
public sealed class PdfStructureAttribute
{
    /// <summary>
    ///     The resolver for attribute values.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureAttribute"/> class.
    /// </summary>
    /// <param name="dictionary">The attribute dictionary (a stream's dictionary when the attribute object is a stream).</param>
    /// <param name="owner">The owner name, or null when <c>/O</c> is missing or not a name.</param>
    /// <param name="ns">The namespace of an <c>/NSO</c> attribute object, or null.</param>
    /// <param name="revision">The revision number written after the object, or 0.</param>
    /// <param name="className">The class the attribute object belongs to, or null when it is the element's own.</param>
    /// <param name="resolver">The resolver for attribute values.</param>
    internal PdfStructureAttribute(
        PdfDictionary dictionary,
        PdfName? owner,
        PdfStructureNamespace? ns,
        int revision,
        PdfName? className,
        IPdfObjectResolver resolver)
    {
        Dictionary = dictionary;
        Owner = owner;
        Namespace = ns;
        Revision = revision;
        ClassName = className;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the owner (<c>/O</c>), such as <c>/Table</c> or <c>/Layout</c>; null when the attribute object has
    ///     none.
    /// </summary>
    public PdfName? Owner { get; }

    /// <summary>
    ///     Gets the namespace of an attribute object owned by <c>/NSO</c> (its <c>/NS</c> entry, PDF 2.0); otherwise
    ///     null.
    /// </summary>
    public PdfStructureNamespace? Namespace { get; }

    /// <summary>
    ///     Gets the attribute dictionary: the attribute object itself, or the dictionary of a stream attribute object.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this snapshot, read once, does not change with
    ///     it. Once a structure builder has been used, the structure entries belong to it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the revision number written after the attribute object in the element's <c>/A</c> array, which tells
    ///     whether the attributes are current; 0 when none is written and for class attributes (whose revision belongs
    ///     to each element's class reference, not to the shared attribute object).
    /// </summary>
    public int Revision { get; }

    /// <summary>
    ///     Gets the attribute class the object comes from, or null when it is one of the element's own attributes.
    /// </summary>
    public PdfName? ClassName { get; }

    /// <summary>
    ///     Gets the value of an attribute, resolved.
    /// </summary>
    /// <param name="key">The attribute name, such as <c>/RowSpan</c>; must not be null.</param>
    /// <returns>The value, or null when the attribute is absent or cannot be loaded.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfObject? Get(PdfName key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Dictionary.Get(key) is { } value ? NameTreeReader.TryResolve(value, _resolver) : null;
    }

    /// <summary>
    ///     Describes the attribute object, for diagnostics.
    /// </summary>
    /// <returns>The owner and the class, for example <c>/Table (class /Cell)</c>.</returns>
    public override string ToString() =>
        ClassName is null ? Owner?.ToString() ?? "(no owner)" : $"{Owner?.ToString() ?? "(no owner)"} (class {ClassName})";
}
