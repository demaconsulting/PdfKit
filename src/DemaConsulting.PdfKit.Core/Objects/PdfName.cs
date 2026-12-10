using System.Text;
using System.Text.Unicode;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF name object (<c>/Type</c>): an atomic symbol used chiefly as a dictionary key.
/// </summary>
/// <remarks>
///     <para>
///         A PDF name is a sequence of bytes, not of characters (ISO 32000-2 §7.3.5), so equality and hashing
///         compare the bytes exactly. <see cref="Value"/> presents the bytes as text: as UTF-8 when they are
///         valid UTF-8 (the encoding PDF 2.0 recommends), otherwise byte for byte as Latin-1 so that no
///         information is lost. The leading slash and any <c>#xx</c> escapes are syntax, not part of the name.
///     </para>
///     <para>
///         Equality is by value, so <c>==</c> compares names and a parsed name equals the predefined
///         <see cref="Type"/>. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfName : PdfObject, IEquatable<PdfName>
{
    /// <summary>
    ///     The bytes of the name, owned exclusively by this instance.
    /// </summary>
    private readonly byte[] _bytes;

    /// <summary>
    ///     The hash of <see cref="_bytes"/>, computed once because names are hashed on every dictionary lookup.
    /// </summary>
    private readonly int _hashCode;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfName"/> class from text.
    /// </summary>
    /// <param name="value">The name without the leading slash; encoded as UTF-8. May be empty.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public PdfName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Encode as UTF-8 (PDF 2.0 recommendation); decode the display value back from the bytes so that a
        // name built from text and the same name read from a file always present the same Value
        _bytes = Encoding.UTF8.GetBytes(value);
        Value = DecodeValue(_bytes);
        _hashCode = ComputeHash(_bytes);
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfName"/> class that takes ownership of a byte array.
    /// </summary>
    /// <param name="bytes">The name bytes; the caller must not modify the array afterwards.</param>
    private PdfName(byte[] bytes)
    {
        _bytes = bytes;
        Value = DecodeValue(bytes);
        _hashCode = ComputeHash(bytes);
    }

    /// <summary>Gets the name <c>/A</c> (annotation action).</summary>
    public static PdfName A { get; } = new("A");

    /// <summary>Gets the name <c>/Annots</c> (page annotations).</summary>
    public static PdfName Annots { get; } = new("Annots");

    /// <summary>Gets the name <c>/ASCII85Decode</c> (ASCII base-85 stream filter).</summary>
    public static PdfName ASCII85Decode { get; } = new("ASCII85Decode");

    /// <summary>Gets the name <c>/ASCIIHexDecode</c> (ASCII hexadecimal stream filter).</summary>
    public static PdfName ASCIIHexDecode { get; } = new("ASCIIHexDecode");

    /// <summary>Gets the name <c>/Author</c> (document information).</summary>
    public static PdfName Author { get; } = new("Author");

    /// <summary>Gets the name <c>/B</c> (page article beads).</summary>
    public static PdfName B { get; } = new("B");

    /// <summary>Gets the name <c>/Catalog</c> (document catalog type).</summary>
    public static PdfName Catalog { get; } = new("Catalog");

    /// <summary>Gets the name <c>/Contents</c> (page content streams).</summary>
    public static PdfName Contents { get; } = new("Contents");

    /// <summary>Gets the name <c>/Count</c> (page tree node page count).</summary>
    public static PdfName Count { get; } = new("Count");

    /// <summary>Gets the name <c>/CreationDate</c> (document information).</summary>
    public static PdfName CreationDate { get; } = new("CreationDate");

    /// <summary>Gets the name <c>/Creator</c> (document information).</summary>
    public static PdfName Creator { get; } = new("Creator");

    /// <summary>Gets the name <c>/CropBox</c> (page crop box).</summary>
    public static PdfName CropBox { get; } = new("CropBox");

    /// <summary>Gets the name <c>/D</c> (action destination).</summary>
    public static PdfName D { get; } = new("D");

    /// <summary>Gets the name <c>/DecodeParms</c> (stream filter parameters).</summary>
    public static PdfName DecodeParms { get; } = new("DecodeParms");

    /// <summary>Gets the name <c>/Dest</c> (annotation destination).</summary>
    public static PdfName Dest { get; } = new("Dest");

    /// <summary>Gets the name <c>/Encrypt</c> (trailer encryption dictionary).</summary>
    public static PdfName Encrypt { get; } = new("Encrypt");

    /// <summary>Gets the name <c>/Extends</c> (object stream extension).</summary>
    public static PdfName Extends { get; } = new("Extends");

    /// <summary>Gets the name <c>/Filter</c> (stream filters).</summary>
    public static PdfName Filter { get; } = new("Filter");

    /// <summary>Gets the name <c>/First</c> (object stream first object offset).</summary>
    public static PdfName First { get; } = new("First");

    /// <summary>Gets the name <c>/FlateDecode</c> (zlib/deflate stream filter).</summary>
    public static PdfName FlateDecode { get; } = new("FlateDecode");

    /// <summary>Gets the name <c>/ID</c> (trailer file identifier).</summary>
    public static PdfName ID { get; } = new("ID");

    /// <summary>Gets the name <c>/Index</c> (cross-reference stream subsections).</summary>
    public static PdfName Index { get; } = new("Index");

    /// <summary>Gets the name <c>/Info</c> (trailer document information).</summary>
    public static PdfName Info { get; } = new("Info");

    /// <summary>Gets the name <c>/Keywords</c> (document information).</summary>
    public static PdfName Keywords { get; } = new("Keywords");

    /// <summary>Gets the name <c>/Kids</c> (page tree node children).</summary>
    public static PdfName Kids { get; } = new("Kids");

    /// <summary>Gets the name <c>/Length</c> (stream length).</summary>
    public static PdfName Length { get; } = new("Length");

    /// <summary>Gets the name <c>/MediaBox</c> (page media box).</summary>
    public static PdfName MediaBox { get; } = new("MediaBox");

    /// <summary>Gets the name <c>/Metadata</c> (metadata stream).</summary>
    public static PdfName Metadata { get; } = new("Metadata");

    /// <summary>Gets the name <c>/ModDate</c> (document information).</summary>
    public static PdfName ModDate { get; } = new("ModDate");

    /// <summary>Gets the name <c>/N</c> (object stream object count).</summary>
    public static PdfName N { get; } = new("N");

    /// <summary>Gets the name <c>/ObjStm</c> (object stream type).</summary>
    public static PdfName ObjStm { get; } = new("ObjStm");

    /// <summary>Gets the name <c>/P</c> (annotation page).</summary>
    public static PdfName P { get; } = new("P");

    /// <summary>Gets the name <c>/Page</c> (page object type).</summary>
    public static PdfName Page { get; } = new("Page");

    /// <summary>Gets the name <c>/Pages</c> (page tree node type and catalog entry).</summary>
    public static PdfName Pages { get; } = new("Pages");

    /// <summary>Gets the name <c>/Parent</c> (page tree parent).</summary>
    public static PdfName Parent { get; } = new("Parent");

    /// <summary>Gets the name <c>/Prev</c> (previous cross-reference section).</summary>
    public static PdfName Prev { get; } = new("Prev");

    /// <summary>Gets the name <c>/Producer</c> (document information).</summary>
    public static PdfName Producer { get; } = new("Producer");

    /// <summary>Gets the name <c>/Resources</c> (page resources).</summary>
    public static PdfName Resources { get; } = new("Resources");

    /// <summary>Gets the name <c>/Root</c> (trailer document catalog).</summary>
    public static PdfName Root { get; } = new("Root");

    /// <summary>Gets the name <c>/Rotate</c> (page rotation).</summary>
    public static PdfName Rotate { get; } = new("Rotate");

    /// <summary>Gets the name <c>/Size</c> (cross-reference size).</summary>
    public static PdfName Size { get; } = new("Size");

    /// <summary>Gets the name <c>/StructParent</c> (annotation structure parent key).</summary>
    public static PdfName StructParent { get; } = new("StructParent");

    /// <summary>Gets the name <c>/StructParents</c> (page structure parents key).</summary>
    public static PdfName StructParents { get; } = new("StructParents");

    /// <summary>Gets the name <c>/Subject</c> (document information).</summary>
    public static PdfName Subject { get; } = new("Subject");

    /// <summary>Gets the name <c>/Subtype</c> (object subtype).</summary>
    public static PdfName Subtype { get; } = new("Subtype");

    /// <summary>Gets the name <c>/Title</c> (document information).</summary>
    public static PdfName Title { get; } = new("Title");

    /// <summary>Gets the name <c>/Type</c> (object type).</summary>
    public static PdfName Type { get; } = new("Type");

    /// <summary>Gets the name <c>/Version</c> (catalog version override).</summary>
    public static PdfName Version { get; } = new("Version");

    /// <summary>Gets the name <c>/W</c> (cross-reference stream field widths).</summary>
    public static PdfName W { get; } = new("W");

    /// <summary>Gets the name <c>/XRef</c> (cross-reference stream type).</summary>
    public static PdfName XRef { get; } = new("XRef");

    /// <summary>Gets the name <c>/XRefStm</c> (hybrid-file cross-reference stream offset).</summary>
    public static PdfName XRefStm { get; } = new("XRefStm");

    /// <summary>
    ///     Gets the name as text, without the leading slash.
    /// </summary>
    /// <remarks>
    ///     UTF-8 decoding of the bytes when they are valid UTF-8; otherwise each byte becomes the character
    ///     with the same code (Latin-1), so distinct byte sequences stay distinguishable.
    /// </remarks>
    public string Value { get; }

    /// <summary>
    ///     Gets the bytes of the name, without the leading slash and with <c>#xx</c> escapes already decoded.
    /// </summary>
    public ReadOnlyMemory<byte> Bytes => _bytes;

    /// <summary>
    ///     Creates a name from its raw bytes, as a parser reads them from a file.
    /// </summary>
    /// <param name="bytes">The name bytes, with <c>#xx</c> escapes already decoded; copied by this method.</param>
    /// <returns>A new name holding a private copy of <paramref name="bytes"/>.</returns>
    public static PdfName FromBytes(ReadOnlySpan<byte> bytes) => new(bytes.ToArray());

    /// <summary>
    ///     Determines whether two names are equal.
    /// </summary>
    /// <param name="left">The first name; may be <see langword="null"/>.</param>
    /// <param name="right">The second name; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are null or both have the same bytes.</returns>
    public static bool operator ==(PdfName? left, PdfName? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>
    ///     Determines whether two names differ.
    /// </summary>
    /// <param name="left">The first name; may be <see langword="null"/>.</param>
    /// <param name="right">The second name; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the names are not equal.</returns>
    public static bool operator !=(PdfName? left, PdfName? right) => !(left == right);

    /// <summary>
    ///     Determines whether this name has the same bytes as another.
    /// </summary>
    /// <param name="other">The other name; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the byte sequences are identical.</returns>
    public bool Equals(PdfName? other) =>
        other is not null && (ReferenceEquals(this, other) ||
                              (_hashCode == other._hashCode && _bytes.AsSpan().SequenceEqual(other._bytes)));

    /// <summary>
    ///     Determines whether an object is a name with the same bytes as this one.
    /// </summary>
    /// <param name="obj">The object to compare with; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="obj"/> is a <see cref="PdfName"/> with identical bytes.</returns>
    public override bool Equals(object? obj) => obj is PdfName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _hashCode;

    /// <summary>
    ///     Returns the name with its leading slash, for diagnostics.
    /// </summary>
    /// <returns>A slash followed by <see cref="Value"/>, for example <c>/Type</c>.</returns>
    public override string ToString() => "/" + Value;

    /// <summary>
    ///     Computes a hash of name bytes that is stable for the lifetime of the process.
    /// </summary>
    /// <param name="bytes">The name bytes.</param>
    /// <returns>The hash code.</returns>
    private static int ComputeHash(byte[] bytes)
    {
        var hash = new HashCode();
        hash.AddBytes(bytes);
        return hash.ToHashCode();
    }

    /// <summary>
    ///     Converts name bytes to display text without losing information.
    /// </summary>
    /// <param name="bytes">The name bytes.</param>
    /// <returns>The UTF-8 text when the bytes are valid UTF-8; otherwise the Latin-1 text.</returns>
    private static string DecodeValue(byte[] bytes) =>
        Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : Encoding.Latin1.GetString(bytes);
}
