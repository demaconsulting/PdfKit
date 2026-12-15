using System.Collections.Frozen;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The predefined names that the library uses most often, created once and shared.
/// </summary>
/// <remarks>
///     The names are an implementation convenience, not a contract, so the set is internal: a partial list invites
///     consumers to depend on which names happen to be predefined. A consumer creates any name with
///     <see cref="PdfName.Of(string)"/> or the <see cref="PdfName(string)"/> constructor; the names compare by value,
///     so the result equals the predefined one. The instances are immutable and thread-safe.
/// </remarks>
internal static class PdfNames
{
    /// <summary>Gets the name <c>/A</c> (annotation action).</summary>
    internal static PdfName A { get; } = new("A");

    /// <summary>Gets the name <c>/Annots</c> (page annotations).</summary>
    internal static PdfName Annots { get; } = new("Annots");

    /// <summary>Gets the name <c>/ASCII85Decode</c> (ASCII base-85 stream filter).</summary>
    internal static PdfName ASCII85Decode { get; } = new("ASCII85Decode");

    /// <summary>Gets the name <c>/ASCIIHexDecode</c> (ASCII hexadecimal stream filter).</summary>
    internal static PdfName ASCIIHexDecode { get; } = new("ASCIIHexDecode");

    /// <summary>Gets the name <c>/Author</c> (document information).</summary>
    internal static PdfName Author { get; } = new("Author");

    /// <summary>Gets the name <c>/B</c> (page article beads).</summary>
    internal static PdfName B { get; } = new("B");

    /// <summary>Gets the name <c>/Catalog</c> (document catalog type).</summary>
    internal static PdfName Catalog { get; } = new("Catalog");

    /// <summary>Gets the name <c>/Contents</c> (page content streams).</summary>
    internal static PdfName Contents { get; } = new("Contents");

    /// <summary>Gets the name <c>/Count</c> (page tree node page count).</summary>
    internal static PdfName Count { get; } = new("Count");

    /// <summary>Gets the name <c>/CreationDate</c> (document information).</summary>
    internal static PdfName CreationDate { get; } = new("CreationDate");

    /// <summary>Gets the name <c>/Creator</c> (document information).</summary>
    internal static PdfName Creator { get; } = new("Creator");

    /// <summary>Gets the name <c>/CropBox</c> (page crop box).</summary>
    internal static PdfName CropBox { get; } = new("CropBox");

    /// <summary>Gets the name <c>/D</c> (action destination).</summary>
    internal static PdfName D { get; } = new("D");

    /// <summary>Gets the name <c>/DecodeParms</c> (stream filter parameters).</summary>
    internal static PdfName DecodeParms { get; } = new("DecodeParms");

    /// <summary>Gets the name <c>/Dest</c> (annotation destination).</summary>
    internal static PdfName Dest { get; } = new("Dest");

    /// <summary>Gets the name <c>/Encrypt</c> (trailer encryption dictionary).</summary>
    internal static PdfName Encrypt { get; } = new("Encrypt");

    /// <summary>Gets the name <c>/Extends</c> (object stream extension).</summary>
    internal static PdfName Extends { get; } = new("Extends");

    /// <summary>Gets the name <c>/Filter</c> (stream filters).</summary>
    internal static PdfName Filter { get; } = new("Filter");

    /// <summary>Gets the name <c>/First</c> (object stream first object offset).</summary>
    internal static PdfName First { get; } = new("First");

    /// <summary>Gets the name <c>/FlateDecode</c> (zlib/deflate stream filter).</summary>
    internal static PdfName FlateDecode { get; } = new("FlateDecode");

    /// <summary>Gets the name <c>/ID</c> (trailer file identifier).</summary>
    internal static PdfName ID { get; } = new("ID");

    /// <summary>Gets the name <c>/Index</c> (cross-reference stream subsections).</summary>
    internal static PdfName Index { get; } = new("Index");

    /// <summary>Gets the name <c>/Info</c> (trailer document information).</summary>
    internal static PdfName Info { get; } = new("Info");

    /// <summary>Gets the name <c>/Keywords</c> (document information).</summary>
    internal static PdfName Keywords { get; } = new("Keywords");

    /// <summary>Gets the name <c>/Kids</c> (page tree node children).</summary>
    internal static PdfName Kids { get; } = new("Kids");

    /// <summary>Gets the name <c>/Length</c> (stream length).</summary>
    internal static PdfName Length { get; } = new("Length");

    /// <summary>Gets the name <c>/MediaBox</c> (page media box).</summary>
    internal static PdfName MediaBox { get; } = new("MediaBox");

    /// <summary>Gets the name <c>/Metadata</c> (metadata stream).</summary>
    internal static PdfName Metadata { get; } = new("Metadata");

    /// <summary>Gets the name <c>/ModDate</c> (document information).</summary>
    internal static PdfName ModDate { get; } = new("ModDate");

    /// <summary>Gets the name <c>/N</c> (object stream object count).</summary>
    internal static PdfName N { get; } = new("N");

    /// <summary>Gets the name <c>/ObjStm</c> (object stream type).</summary>
    internal static PdfName ObjStm { get; } = new("ObjStm");

    /// <summary>Gets the name <c>/P</c> (annotation page).</summary>
    internal static PdfName P { get; } = new("P");

    /// <summary>Gets the name <c>/Page</c> (page object type).</summary>
    internal static PdfName Page { get; } = new("Page");

    /// <summary>Gets the name <c>/Pages</c> (page tree node type and catalog entry).</summary>
    internal static PdfName Pages { get; } = new("Pages");

    /// <summary>Gets the name <c>/Parent</c> (page tree parent).</summary>
    internal static PdfName Parent { get; } = new("Parent");

    /// <summary>Gets the name <c>/Prev</c> (previous cross-reference section).</summary>
    internal static PdfName Prev { get; } = new("Prev");

    /// <summary>Gets the name <c>/Producer</c> (document information).</summary>
    internal static PdfName Producer { get; } = new("Producer");

    /// <summary>Gets the name <c>/Resources</c> (page resources).</summary>
    internal static PdfName Resources { get; } = new("Resources");

    /// <summary>Gets the name <c>/Root</c> (trailer document catalog).</summary>
    internal static PdfName Root { get; } = new("Root");

    /// <summary>Gets the name <c>/Rotate</c> (page rotation).</summary>
    internal static PdfName Rotate { get; } = new("Rotate");

    /// <summary>Gets the name <c>/Size</c> (cross-reference size).</summary>
    internal static PdfName Size { get; } = new("Size");

    /// <summary>Gets the name <c>/StructParent</c> (annotation structure parent key).</summary>
    internal static PdfName StructParent { get; } = new("StructParent");

    /// <summary>Gets the name <c>/StructParents</c> (page structure parents key).</summary>
    internal static PdfName StructParents { get; } = new("StructParents");

    /// <summary>Gets the name <c>/Subject</c> (document information).</summary>
    internal static PdfName Subject { get; } = new("Subject");

    /// <summary>Gets the name <c>/Subtype</c> (object subtype).</summary>
    internal static PdfName Subtype { get; } = new("Subtype");

    /// <summary>Gets the name <c>/Title</c> (document information).</summary>
    internal static PdfName Title { get; } = new("Title");

    /// <summary>Gets the name <c>/Trapped</c> (document information).</summary>
    internal static PdfName Trapped { get; } = new("Trapped");

    /// <summary>Gets the name <c>/Type</c> (object type).</summary>
    internal static PdfName Type { get; } = new("Type");

    /// <summary>Gets the name <c>/Version</c> (catalog version override).</summary>
    internal static PdfName Version { get; } = new("Version");

    /// <summary>Gets the name <c>/W</c> (cross-reference stream field widths).</summary>
    internal static PdfName W { get; } = new("W");

    /// <summary>Gets the name <c>/XRef</c> (cross-reference stream type).</summary>
    internal static PdfName XRef { get; } = new("XRef");

    /// <summary>Gets the name <c>/XRefStm</c> (hybrid-file cross-reference stream offset).</summary>
    internal static PdfName XRefStm { get; } = new("XRefStm");

    /// <summary>
    ///     The predefined names by their text, for <see cref="PdfName.Of(string)"/>. Declared after the names, because
    ///     static members are initialized in the order they are written.
    /// </summary>
    private static readonly FrozenDictionary<string, PdfName> Known = new[]
    {
        A, Annots, ASCII85Decode, ASCIIHexDecode, Author, B, Catalog, Contents, Count, CreationDate, Creator, CropBox, D,
        DecodeParms, Dest, Encrypt, Extends, Filter, First, FlateDecode, ID, Index, Info, Keywords, Kids, Length,
        MediaBox, Metadata, ModDate, N, ObjStm, P, Page, Pages, Parent, Prev, Producer, Resources, Root, Rotate, Size,
        StructParent, StructParents, Subject, Subtype, Title, Trapped, Type, Version, W, XRef, XRefStm,
    }.ToFrozenDictionary(name => name.Value, StringComparer.Ordinal);

    /// <summary>
    ///     Finds the predefined name with a text.
    /// </summary>
    /// <param name="value">The text of the name, without the leading slash.</param>
    /// <returns>The shared name, or null when the library has no shared name with that text.</returns>
    internal static PdfName? Find(string value) => Known.GetValueOrDefault(value);
}
