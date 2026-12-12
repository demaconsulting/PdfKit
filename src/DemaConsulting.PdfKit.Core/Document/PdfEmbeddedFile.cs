using System.Security.Cryptography;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One file embedded in a PDF document: where it was found, its name and descriptive entries, and its data,
///     decoded on request.
/// </summary>
/// <remarks>
///     <para>
///         <b>What it describes.</b> A file specification (ISO 32000-2 §7.11) names a file and, when the file is
///         embedded, points to a stream that holds its bytes. <see cref="PdfEmbeddedFiles"/> lists the embedded files
///         of a document: those in the catalog's name tree (the attachments a reader lists), those attached to pages by
///         file attachment annotations, and the associated files (<c>/AF</c>) of the catalog and the pages. This type
///         is one of them. The properties are read when the list is read; nothing is decoded until
///         <see cref="GetBytes()"/>, <see cref="GetBytes(long)"/>, or <see cref="OpenRead"/> is called.
///     </para>
///     <para>
///         <b>The name is untrusted text.</b> <see cref="Name"/> is whatever the file's author wrote: it may contain
///         path separators, <c>..</c>, drive letters, device names, or control characters. A program that writes the
///         file to disk must reduce it to a safe file name of its own choosing; the library never writes files.
///     </para>
///     <para>
///         <b>The data.</b> The bytes are decoded through all of the stream's filters. Each filter's output is limited
///         to 512 MiB, and <see cref="GetBytes(long)"/> lets the caller set a tighter limit, so that a hostile file
///         cannot exhaust memory; exceeding the limit throws <see cref="PdfFormatException"/>. In an encrypted document
///         the stream is already decrypted when the document is opened; the data of a file whose relationship is
///         <c>EncryptedPayload</c> is its stored bytes, which only the application that knows the payload's own
///         encryption can use. Every call decodes afresh and returns a new array that the caller owns.
///     </para>
///     <para>
///         Instances are created only by the library and are immutable apart from the dictionaries they expose, which
///         are the document's own mutable dictionaries. Reading the properties is thread-safe.
///     </para>
/// </remarks>
public sealed class PdfEmbeddedFile
{
    /// <summary>
    ///     The resolver used to decode the stream: the document the file belongs to.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The checksum bytes (<c>/Params /CheckSum</c>), or null.
    /// </summary>
    private readonly byte[]? _checkSumBytes;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfEmbeddedFile"/> class.
    /// </summary>
    /// <param name="fileSpecification">The file specification dictionary.</param>
    /// <param name="stream">The embedded file stream.</param>
    /// <param name="resolver">The resolver that decodes the stream.</param>
    /// <param name="checkSumBytes">The checksum bytes, or null.</param>
    internal PdfEmbeddedFile(PdfDictionary fileSpecification, PdfStream stream, IPdfObjectResolver resolver, byte[]? checkSumBytes)
    {
        FileSpecification = fileSpecification;
        Stream = stream;
        _resolver = resolver;
        _checkSumBytes = checkSumBytes;
        CheckSum = checkSumBytes is null ? null : Convert.ToHexString(checkSumBytes).ToLowerInvariant();
    }

    /// <summary>
    ///     Gets the places the file was found: one or more of <see cref="PdfEmbeddedFileSource.NameTree"/>,
    ///     <see cref="PdfEmbeddedFileSource.Annotation"/>, and <see cref="PdfEmbeddedFileSource.Associated"/>.
    /// </summary>
    public PdfEmbeddedFileSource Source { get; internal set; }

    /// <summary>
    ///     Gets the file name: the Unicode name (<c>/UF</c>) when there is one, else the name (<c>/F</c>), else the key
    ///     the file has in the name tree; null when there is none. Untrusted text (see the remarks).
    /// </summary>
    public string? Name { get; internal init; }

    /// <summary>
    ///     Gets the key the file has in the embedded-files name tree, or null when it was not found there.
    /// </summary>
    public string? TreeName { get; internal set; }

    /// <summary>
    ///     Gets the zero-based index of the page the file is tied to, or null.
    /// </summary>
    /// <remarks>
    ///     Set for a file found as a file attachment annotation (the page of the annotation) and for a file listed in a
    ///     page's associated files; null for files found only in the name tree or the catalog's associated files.
    /// </remarks>
    public int? PageIndex { get; internal set; }

    /// <summary>
    ///     Gets the file attachment annotation that attaches the file to its page, or null when the file was not found
    ///     as an annotation or the annotation cannot be read from the page.
    /// </summary>
    public PdfAnnotation? Annotation { get; internal set; }

    /// <summary>
    ///     Gets the identifier of the embedded file stream when it is an indirect object, or null.
    /// </summary>
    public PdfObjectId? ObjectId { get; internal init; }

    /// <summary>
    ///     Gets the file specification dictionary, the document's own mutable dictionary.
    /// </summary>
    public PdfDictionary FileSpecification { get; }

    /// <summary>
    ///     Gets the embedded file stream, with the stored (filtered) bytes in <see cref="PdfStream.EncodedData"/>. Use
    ///     <see cref="GetBytes()"/> for the file's own bytes.
    /// </summary>
    public PdfStream Stream { get; }

    /// <summary>
    ///     Gets the description of the file (<c>/Desc</c>), or null when there is none.
    /// </summary>
    public string? Description { get; internal init; }

    /// <summary>
    ///     Gets the media type (MIME type) of the file, such as <c>application/pdf</c>, from the stream's
    ///     <c>/Subtype</c> name with its <c>#2F</c> escape decoded; null when there is none.
    /// </summary>
    public string? MediaType { get; internal init; }

    /// <summary>
    ///     Gets the relationship of the file to the document (<c>/AFRelationship</c>), such as <c>Source</c>,
    ///     <c>Data</c>, <c>Alternative</c>, <c>Supplement</c>, <c>EncryptedPayload</c>, <c>FormData</c>,
    ///     <c>Schema</c>, or <c>Unspecified</c>; another name is returned as written, and null when there is none.
    /// </summary>
    public string? Relationship { get; internal init; }

    /// <summary>
    ///     Gets the size of the decoded file in bytes as the document states it (<c>/Params /Size</c>), or null when it
    ///     does not. The document's statement is not checked against the data.
    /// </summary>
    public long? Size { get; internal init; }

    /// <summary>
    ///     Gets the length in bytes of the stored data (<see cref="PdfStream.EncodedData"/>), before the filters are
    ///     undone.
    /// </summary>
    public long EncodedSize => Stream.EncodedData.Length;

    /// <summary>
    ///     Gets the creation date of the file (<c>/Params /CreationDate</c>), or null when there is none or it cannot
    ///     be parsed.
    /// </summary>
    public DateTimeOffset? Created { get; internal init; }

    /// <summary>
    ///     Gets the modification date of the file (<c>/Params /ModDate</c>), or null when there is none or it cannot be
    ///     parsed.
    /// </summary>
    public DateTimeOffset? Modified { get; internal init; }

    /// <summary>
    ///     Gets the checksum the document states (<c>/Params /CheckSum</c>) as lowercase hexadecimal digits, or null
    ///     when there is none. See <see cref="VerifyCheckSum"/>.
    /// </summary>
    public string? CheckSum { get; }

    /// <summary>
    ///     Gets the values of the file's columns in a portfolio (<c>/CI</c>) as text, by the key of the schema field
    ///     (see <see cref="PdfPortfolioField.Key"/>); empty when there are none.
    /// </summary>
    /// <remarks>
    ///     Strings, names, and numbers are rendered as text; a date stays in its stored form (see
    ///     <see cref="PdfDate.TryParse(string?, out DateTimeOffset)"/>); a value with a prefix
    ///     (<c>/P</c>) is rendered with the prefix first. At most 100 entries are read.
    /// </remarks>
    public IReadOnlyDictionary<string, string> CollectionItem { get; internal init; } = new Dictionary<string, string>();

    /// <summary>
    ///     Decodes the file's data through all of the stream's filters.
    /// </summary>
    /// <remarks>
    ///     Each filter's output is limited to 512 MiB. Nothing is cached: every call decodes afresh and returns a new
    ///     array that the caller owns. Use <see cref="GetBytes(long)"/> to set a tighter limit.
    /// </remarks>
    /// <returns>The decoded bytes.</returns>
    /// <exception cref="PdfFormatException">Thrown when the filters or data are malformed or the output exceeds the limit.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the decoding needs it.</exception>
    public byte[] GetBytes() => Stream.DecodeToArray(_resolver, PdfStream.MaxDecodedBytes);

    /// <summary>
    ///     Decodes the file's data through all of the stream's filters, with a given limit.
    /// </summary>
    /// <param name="maxBytes">
    ///     The largest output any one filter may produce, between zero and <see cref="Array.MaxLength"/>. The limit is
    ///     checked while decoding, so a file that would exceed it is refused without being fully decoded.
    /// </param>
    /// <returns>The decoded bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filters or data are malformed or the output exceeds <paramref name="maxBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the decoding needs it.</exception>
    public byte[] GetBytes(long maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBytes, Array.MaxLength);
        return Stream.DecodeToArray(_resolver, maxBytes);
    }

    /// <summary>
    ///     Opens the file's decoded data for reading.
    /// </summary>
    /// <remarks>
    ///     The data is decoded as by <see cref="GetBytes()"/> and held in memory; the returned stream is read-only and
    ///     seekable, and the caller disposes it.
    /// </remarks>
    /// <returns>A read-only stream over the decoded bytes.</returns>
    /// <exception cref="PdfFormatException">Thrown when the filters or data are malformed or the output exceeds the limit.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the decoding needs it.</exception>
    public System.IO.Stream OpenRead() => new MemoryStream(GetBytes(), writable: false);

    /// <summary>
    ///     Compares the MD5 digest of the decoded data with the checksum the document states.
    /// </summary>
    /// <remarks>
    ///     The checksum is verified only when the document states a 16-byte value (an MD5 digest, as the PDF
    ///     specification defines it) and the platform provides MD5; MD5 is used here only to detect damage, not for
    ///     security.
    /// </remarks>
    /// <returns>
    ///     <see langword="true"/> when the digest equals the checksum, <see langword="false"/> when it differs, and
    ///     <see langword="null"/> when the document states no checksum, the checksum is not 16 bytes, or the platform
    ///     does not provide MD5.
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown when the filters or data are malformed or the output exceeds the limit.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the decoding needs it.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 §7.11.4 defines the embedded file checksum as an MD5 digest; it only detects damage.")]
    public bool? VerifyCheckSum()
    {
        if (_checkSumBytes is not { Length: 16 })
        {
            return null;
        }

        var data = GetBytes();
        try
        {
            return MD5.HashData(data).AsSpan().SequenceEqual(_checkSumBytes);
        }
        catch (Exception exception) when (exception is CryptographicException or InvalidOperationException or PlatformNotSupportedException)
        {
            // A platform without MD5 (a FIPS-only configuration) cannot verify
            return null;
        }
    }

    /// <summary>
    ///     Returns a description of the file: its name and size.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString() =>
        $"{Name ?? "(unnamed)"} ({(Size ?? EncodedSize).ToString(System.Globalization.CultureInfo.InvariantCulture)} bytes)";
}
