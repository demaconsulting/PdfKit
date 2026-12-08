using System.Globalization;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A PDF document opened for reading: its version, trailer, catalog, objects, pages, document information,
///     and revisions.
/// </summary>
/// <remarks>
///     <para>
///         Open a document with one of the <c>Open</c> overloads. The cross-reference data is read when the
///         document is opened; when it is missing or damaged, the document is repaired by scanning the file for
///         objects (<see cref="IsRepaired"/>). An encrypted document is opened with its user or owner password,
///         or without a password when the user password is empty, and every string and stream is decrypted as
///         it is loaded.
///     </para>
///     <para>
///         Objects are loaded lazily on first access and cached, so <see cref="GetObject"/> returns the same
///         instance every time. A reference to a free or missing object, or to a stale generation, resolves to
///         <see cref="PdfNull.Instance"/>. The page list and document information are built on first access.
///     </para>
///     <para>
///         Errors detected while opening are thrown by <c>Open</c>: <see cref="PdfFormatException"/> for a file
///         that cannot be read as a PDF document, <see cref="PdfPasswordException"/> for a wrong or missing
///         password, and <see cref="PdfUnsupportedFeatureException"/> for unsupported encryption. A problem found
///         later, while loading an object on demand, is thrown by the member that needed the object, as one of
///         the same exception types. Damage is tolerated where the intent is clear (see the design documentation
///         for the full list), and resource limits keep hostile files from hanging the reader, from overflowing the
///         stack of a thread of any size (nesting the stack has no more room for is refused), and from holding more
///         memory than the documented limits allow.
///     </para>
///     <para>
///         <strong>Ownership and disposal.</strong> The document keeps the file data in memory and holds no file
///         handle or stream. <see cref="Dispose"/> releases the data and the cached objects; afterwards every
///         member, and the content methods of the document's pages, throw <see cref="ObjectDisposedException"/>.
///     </para>
///     <para>
///         <strong>Thread safety.</strong> A document is not thread-safe: loading objects updates shared caches.
///         Use one instance per thread, or synchronize all access to a shared instance. Several documents may
///         read the same data concurrently. The returned objects are the document's own mutable instances and
///         are not synchronized either.
///     </para>
/// </remarks>
public sealed class PdfDocument : IPdfObjectResolver, IDisposable
{
    /// <summary>
    ///     The header marker that precedes the version number.
    /// </summary>
    private static readonly byte[] HeaderMarker = "%PDF-"u8.ToArray();

    /// <summary>
    ///     The object store; <see langword="null"/> once the document is disposed.
    /// </summary>
    private ObjectStore? _store;

    /// <summary>
    ///     The version from the file header.
    /// </summary>
    private readonly Version _headerVersion;

    /// <summary>
    ///     The effective version: the later of the header and catalog versions.
    /// </summary>
    private readonly Version _version;

    /// <summary>
    ///     The revisions, oldest first.
    /// </summary>
    private readonly IReadOnlyList<PdfRevision> _revisions;

    /// <summary>
    ///     The pages, built on first access.
    /// </summary>
    private IReadOnlyList<PdfPage>? _pages;

    /// <summary>
    ///     The document information, read on first access.
    /// </summary>
    private PdfDocumentInfo? _info;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDocument"/> class.
    /// </summary>
    /// <param name="store">The opened object store.</param>
    /// <param name="headerVersion">The version from the file header.</param>
    private PdfDocument(ObjectStore store, Version headerVersion)
    {
        _store = store;
        _headerVersion = headerVersion;
        _version = ReadCatalogVersion(store) is { } catalogVersion && catalogVersion > headerVersion
            ? catalogVersion
            : headerVersion;
        _revisions = store.Sections
            .Select((section, index) => new PdfRevision(
                index,
                section.Offset,
                section.IsStream,
                section.HybridStreamOffset,
                section.EndOffset,
                section.Trailer))
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    ///     Gets the PDF version written in the file header, for example 1.7 for <c>%PDF-1.7</c>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public Version HeaderVersion
    {
        get
        {
            ThrowIfDisposed();
            return _headerVersion;
        }
    }

    /// <summary>
    ///     Gets the PDF version the document conforms to: the catalog's <c>/Version</c> when it is later than the
    ///     header version, which lets an incremental update raise the version (ISO 32000-2 §7.7.2), and otherwise
    ///     the header version.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public Version Version
    {
        get
        {
            ThrowIfDisposed();
            return _version;
        }
    }

    /// <summary>
    ///     Gets the trailer dictionary of the newest revision (for a cross-reference stream, its dictionary; for a
    ///     repaired document, the trailer assembled by the repair scan).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfDictionary Trailer => Store.Trailer;

    /// <summary>
    ///     Gets the document catalog: the root of the document's object hierarchy.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfDictionary Catalog => Store.Catalog;

    /// <summary>
    ///     Gets the document information: title, author, dates, and the other entries of the trailer's
    ///     <c>/Info</c> dictionary.
    /// </summary>
    /// <remarks>
    ///     Read on first access. A document without <c>/Info</c> has an empty dictionary and null values.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the information dictionary cannot be loaded.</exception>
    public PdfDocumentInfo Info
    {
        get
        {
            var store = Store;
            return _info ??= new PdfDocumentInfo(
                Resolve(store.Trailer.Get(PdfName.Info)) as PdfDictionary ?? new PdfDictionary(),
                this);
        }
    }

    /// <summary>
    ///     Gets the pages in document order.
    /// </summary>
    /// <remarks>
    ///     The page tree is walked on first access (see <see cref="PdfPage"/> for the inherited attributes). A
    ///     damaged tree is read as far as it makes sense: kids that are not dictionaries are skipped, a node
    ///     reached twice is visited once, and <c>/Count</c> is not trusted.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the catalog has no page tree, the tree is nested deeper than 64 levels, or a node cannot be
    ///     loaded.
    /// </exception>
    public IReadOnlyList<PdfPage> Pages
    {
        get
        {
            var store = Store;
            return _pages ??= PageTree.Build(store.Catalog, this);
        }
    }

    /// <summary>
    ///     Gets the number of pages, which is the number of pages in <see cref="Pages"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read (see <see cref="Pages"/>).</exception>
    public int PageCount => Pages.Count;

    /// <summary>
    ///     Gets the revisions of the file, oldest first: the original file and each incremental update.
    /// </summary>
    /// <remarks>
    ///     Built from the cross-reference sections when the document is opened. A repaired document has no
    ///     reliable sections and therefore no revisions.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfRevision> Revisions
    {
        get
        {
            ThrowIfDisposed();
            return _revisions;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the document is encrypted.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsEncrypted => Store.IsEncrypted;

    /// <summary>
    ///     Gets a value indicating whether the document had to be repaired: its cross-reference data was rebuilt
    ///     by scanning the file, or an object was found by scanning because its cross-reference entry was wrong.
    /// </summary>
    /// <remarks>
    ///     The second case is discovered when the object is loaded, so the value can change from
    ///     <see langword="false"/> to <see langword="true"/> after the document is opened.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsRepaired => Store.IsRepaired;

    /// <summary>
    ///     Gets the object store, checking that the document is not disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private ObjectStore Store
    {
        get
        {
            ThrowIfDisposed();
            return _store!;
        }
    }

    /// <summary>
    ///     Opens a document from a stream.
    /// </summary>
    /// <remarks>
    ///     The stream is read from its current position to its end into memory, so it may be closed as soon as
    ///     this method returns. The document never closes or disposes the stream; the caller keeps ownership.
    /// </remarks>
    /// <param name="stream">The stream holding the PDF file; must be readable.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(Stream stream, string? password = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream must be readable.", nameof(stream));
        }

        // Copy the rest of the stream; the caller keeps ownership of the stream itself
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Open(new ReadOnlyMemory<byte>(buffer.GetBuffer(), 0, (int)buffer.Length), password);
    }

    /// <summary>
    ///     Opens a document from a file.
    /// </summary>
    /// <remarks>
    ///     The whole file is read into memory and closed before this method returns, so the file is not locked
    ///     while the document is in use.
    /// </remarks>
    /// <param name="path">The path of the PDF file.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be read, for example because it does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when access to the file is denied.</exception>
    /// <exception cref="PdfFormatException">Thrown when the file cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(string path, string? password = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Open(new ReadOnlyMemory<byte>(File.ReadAllBytes(path)), password);
    }

    /// <summary>
    ///     Opens a document from a byte array.
    /// </summary>
    /// <remarks>
    ///     The array is used without copying, so it must not be modified while the document is in use.
    /// </remarks>
    /// <param name="data">The PDF file data.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(byte[] data, string? password = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Open(new ReadOnlyMemory<byte>(data), password);
    }

    /// <summary>
    ///     Opens a document from memory.
    /// </summary>
    /// <remarks>
    ///     The memory is used without copying, so it must not be modified while the document is in use. Several
    ///     documents may share the same memory.
    /// </remarks>
    /// <param name="data">The PDF file data.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data has no <c>%PDF-</c> header with a version in its first 1024 bytes, or neither its
    ///     cross-reference data nor a scan of the file leads to a catalog dictionary.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(ReadOnlyMemory<byte> data, string? password = null)
    {
        try
        {
            // Check the header first, so that a file of another format is rejected quickly
            var headerVersion = ReadHeaderVersion(data.Span);
            return new PdfDocument(ObjectStore.Open(data, password), headerVersion);
        }
        catch (Exception exception) when (ObjectStore.IsUnexpectedFailure(exception))
        {
            throw new PdfFormatException("The data cannot be read as a PDF document.", exception);
        }
    }

    /// <summary>
    ///     Loads an indirect object.
    /// </summary>
    /// <param name="id">The object identifier.</param>
    /// <returns>
    ///     The object, decrypted when the document is encrypted; the same instance on every call.
    ///     <see cref="PdfNull.Instance"/> for a free or missing object or a stale generation.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the object exists but cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the object's object stream or crypt filter is not supported.
    /// </exception>
    public PdfObject GetObject(PdfObjectId id) => Store.GetObject(id);

    /// <summary>
    ///     Follows references until a non-reference object is reached.
    /// </summary>
    /// <param name="value">The value to resolve; may be null.</param>
    /// <returns>
    ///     <see cref="PdfNull.Instance"/> for null; the value itself when it is not a reference; otherwise the
    ///     object the references lead to.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the references form a cycle or an object cannot be read.</exception>
    public PdfObject Resolve(PdfObject? value)
    {
        ThrowIfDisposed();
        return PdfReference.ResolveChain(this, value);
    }

    /// <summary>
    ///     Follows references until a non-reference object is reached, and returns it when it has the requested
    ///     type.
    /// </summary>
    /// <typeparam name="T">The expected object type, for example <see cref="PdfDictionary"/>.</typeparam>
    /// <param name="value">The value to resolve; may be null.</param>
    /// <returns>The resolved object, or <see langword="null"/> when it is not a <typeparamref name="T"/>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the references form a cycle or an object cannot be read.</exception>
    public T? Resolve<T>(PdfObject? value)
        where T : PdfObject =>
        Resolve(value) as T;

    /// <summary>
    ///     Releases the file data and the cached objects.
    /// </summary>
    /// <remarks>
    ///     Afterwards every member throws <see cref="ObjectDisposedException"/>. Calling it more than once has no
    ///     further effect.
    /// </remarks>
    public void Dispose()
    {
        _store = null;
        _pages = null;
        _info = null;
    }

    /// <summary>
    ///     Reads the version from the <c>%PDF-</c> header.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <returns>The header version.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when there is no header in the first 1024 bytes or it has no <c>major.minor</c> version.
    /// </exception>
    private static Version ReadHeaderVersion(ReadOnlySpan<byte> data)
    {
        var offset = CrossReferenceReader.FindHeaderOffset(data);
        if (offset < 0)
        {
            throw new PdfFormatException("The data has no %PDF- header; it is not a PDF file.");
        }

        // The version is the digits, a period, and digits that follow the marker
        var start = offset + HeaderMarker.Length;
        var end = start;
        while (end < data.Length && end - start < 16 && (char.IsAsciiDigit((char)data[end]) || data[end] == (byte)'.'))
        {
            end++;
        }

        var text = System.Text.Encoding.ASCII.GetString(data[start..end]);
        return TryParseVersion(text, out var version)
            ? version
            : throw new PdfFormatException("The %PDF- header has no valid version number.", offset);
    }

    /// <summary>
    ///     Reads the catalog's <c>/Version</c> entry.
    /// </summary>
    /// <remarks>
    ///     The entry is optional and only advisory, so a damaged indirect value means that the catalog has no
    ///     version rather than that the document cannot be opened.
    /// </remarks>
    /// <param name="store">The object store.</param>
    /// <returns>
    ///     The version, or <see langword="null"/> when the entry is missing, is not a valid version name, or is an
    ///     indirect reference to an object that cannot be loaded.
    /// </returns>
    private static Version? ReadCatalogVersion(ObjectStore store)
    {
        PdfObject value;
        try
        {
            value = store.Resolve(store.Catalog.Get(PdfName.Version));
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // A damaged version entry is ignored like an invalid one
            return null;
        }

        return value is PdfName name && TryParseVersion(name.Value, out var version) ? version : null;
    }

    /// <summary>
    ///     Parses a <c>major.minor</c> version number.
    /// </summary>
    /// <param name="text">The text, for example <c>1.7</c>.</param>
    /// <param name="version">The version; null when the text is not valid.</param>
    /// <returns><see langword="true"/> when the text has exactly two non-negative integer parts.</returns>
    private static bool TryParseVersion(string text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Version? version)
    {
        version = null;
        var parts = text.Split('.');
        if (parts.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
        {
            return false;
        }

        version = new Version(major, minor);
        return true;
    }

    /// <summary>
    ///     Throws when the document has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_store is null, this);
}
