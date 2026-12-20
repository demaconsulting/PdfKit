using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A PDF document, opened from a file or created new: its version, trailer, catalog, objects, pages, document
///     information, and revisions, which can be edited and saved.
/// </summary>
/// <remarks>
///     <para>
///         Open a document with one of the <c>Open</c> overloads, or create an empty one with <see cref="Create"/>.
///         The cross-reference data is read when the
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
///         <strong>Editing and saving.</strong> Loaded objects are the document's own mutable instances: edits made
///         to them are found when the document is saved. <see cref="AddObject"/> and <see cref="SetObject"/> add
///         and replace indirect objects. <c>Save</c> and <see cref="ToArray"/> write a complete new file (the
///         default), or an incremental update that appends only the new and changed objects to the unchanged
///         original bytes (see <see cref="PdfSaveOptions"/>). Saving never changes the document in memory, which
///         keeps describing the file it was opened from: to build further incremental updates on a saved update,
///         open the saved file.
///     </para>
///     <para>
///         <strong>Merging and splitting.</strong> The methods <see cref="ImportPages(PdfDocument, IEnumerable{int}, PdfImportOptions?)"/>
///         and <see cref="AppendDocument(PdfDocument, PdfImportOptions?)"/> copy pages from another document with
///         everything they use. The document-level features of the pages (outline items, form fields, and the logical
///         structure of tagged content) are imported too by default; pass a <see cref="PdfImportOptions"/> to turn
///         features off, to group the imported items under one new item, or to take the document information.
///         <see cref="RemovePage"/> takes a page's outline items, form-field widgets, and structure content with it.
///         See <see cref="PdfImportOptions"/> for an example.
///     </para>
///     <para>
///         <strong>Raw object access.</strong> <see cref="Catalog"/>, <see cref="Trailer"/>, <see cref="GetObject"/>,
///         <see cref="Resolve(PdfObject?)"/>, <see cref="AddObject"/>, and <see cref="SetObject"/> give access to the
///         object graph for everything the typed model does not cover (for example <c>/OutputIntents</c>,
///         <c>/OpenAction</c>, or the security store of a signed file; the viewer preferences, the page layout, and the
///         page mode have typed members, <see cref="ViewerPreferences"/>, <see cref="PageLayout"/>, and
///         <see cref="PageMode"/>). The library guarantees that a document
///         returns its own cached instance for an object number, that every edit made in place to an array or a
///         dictionary is saved, that a stream is immutable and is replaced with <see cref="SetObject"/>, and that a
///         save never changes the document in memory. The caller owns the validity of what it writes (the library
///         does not check conformance to ISO 32000), keeps typed read models in step (a model such as
///         <see cref="PdfForm"/> is a snapshot unless its documentation says it is live), does not edit the entries a
///         document-feature builder owns after using it, and does not put an object of one document into another.
///         See the user guide chapter "Working with the Raw Object Graph".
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
/// <example>
///     Open a file (with the password when it is encrypted), inspect its pages, information, and encryption, edit it, and
///     save an incremental update that keeps the original bytes (and so any digital signature) unchanged:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     // The password is used only when the file is encrypted; without one, the empty password is tried
///     using var document = PdfDocument.Open("contract.pdf", password: "user-secret");
///
///     // Inspect the pages, the document information, and how an encrypted file was opened
///     Console.WriteLine($"{document.PageCount} pages, PDF {document.HeaderVersion}, repaired: {document.IsRepaired}");
///     Console.WriteLine($"Title: {document.Info.Title}; author: {document.Info.Author}");
///     var first = document.Pages[0];
///     Console.WriteLine($"Page 1: {first.MediaBox}, rotated {first.Rotation}, shown {first.DisplayWidth} x {first.DisplayHeight}");
///
///     if (document.Encryption is { } encryption)
///     {
///         Console.WriteLine($"{encryption.Algorithm}, {encryption.KeyLengthBits}-bit key, opened with {encryption.Credential}");
///         Console.WriteLine($"Printing allowed: {encryption.Permissions.HasFlag(PdfPermissions.Print)}");
///
///         // An encrypted document cannot be updated in place; a full save writes a decrypted copy, or one protected
///         // anew with PdfSaveOptions.Encryption, but only when you ask for it
///         document.Save("contract-decrypted.pdf", new PdfSaveOptions { RemoveEncryption = true });
///     }
///     else
///     {
///         // Edit, then append an update: the original bytes stay exactly as they were and only the changed objects
///         // are added, so earlier digital signatures remain valid
///         document.Info.Title = "Contract (reviewed)";
///         document.Save("contract-updated.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
///     }
///     </code>
/// </example>
/// <example>
///     Read what a reader shows of a file: the information, the typed XMP properties, the page labels, the outline, the
///     form fields, and the review comments with their replies and state, then what was tolerated while reading:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("report.pdf"); // Open(path, password) for an encrypted file
///
///     // Document level: information, the typed XMP properties (null without an XMP packet), language, and the page labels
///     Console.WriteLine($"{document.Info.Title} by {document.Info.Author}: {document.PageCount} pages, language {document.Language}");
///
///     // What a viewer does on open: whether the title is shown, and whether the bookmarks open (null means the file does not say)
///     var showsTitle = document.ViewerPreferences.DisplayDocTitle == true;
///     var opensWithBookmarks = document.PageMode == PdfPageMode.UseOutlines;
///     Console.WriteLine($"Title shown: {showsTitle}, bookmarks open: {opensWithBookmarks}, layout {document.PageLayout}");
///     var xmp = document.GetXmpInfo();
///     Console.WriteLine($"XMP title {xmp?.Title}, creators {string.Join(", ", xmp?.Creators ?? [])}, PDF/A part {xmp?.PdfA?.Part}");
///     Console.WriteLine($"Page 2 is labeled '{document.Pages[1].Label}'; label 'ii' is page index {(document.PageLabels.TryGetPageIndex("ii", out var index) ? index : -1)}");
///
///     // The outline: the author's own table of contents, in reading order
///     foreach (var item in document.Outline.Descendants())
///     {
///         var page = item.PageIndex is { } target ? document.GetPageLabel(target) : "?";
///         Console.WriteLine($"{new string(' ', item.Level * 2)}{item.Title} (page {page})");
///     }
///
///     // Form fields with their inherited type and value
///     foreach (var field in document.Form.TerminalFields)
///     {
///         Console.WriteLine($"{field.FullName} ({field.FieldType}) = {field.Value}");
///     }
///
///     // Review comments: replies hang off the comment they answer, and the review state is the latest decision
///     foreach (var annotation in document.Pages[0].GetAnnotations().Where(annotation =&gt; annotation.IsMarkup &amp;&amp; annotation.InReplyTo is null))
///     {
///         var state = annotation.GetReviewState();
///         Console.WriteLine($"{annotation.Title}: {annotation.Contents} [{state.ReviewState ?? "no state"} {state.ChangeTime:u}], {annotation.Replies.Count} reply(ies)");
///         foreach (var reply in annotation.Replies)
///         {
///             Console.WriteLine($"  {reply.Title}: {reply.Contents}");
///         }
///     }
///
///     // What was tolerated while reading, with stable codes
///     foreach (var issue in document.Issues.Concat(document.Outline.Issues).Concat(document.Form.Issues))
///     {
///         Console.WriteLine($"{issue.Severity} {issue.Code} (page {issue.PageIndex + 1}): {issue.Message}");
///     }
///     </code>
/// </example>
public sealed partial class PdfDocument : IPdfObjectResolver, IDisposable
{
    /// <summary>
    ///     The header marker that precedes the version number.
    /// </summary>
    private static readonly byte[] HeaderMarker = "%PDF-"u8.ToArray();

    /// <summary>
    ///     The message of the exception for data that has no header and no PDF structure.
    /// </summary>
    private const string NotAPdfMessage = "The data has no %PDF- header; it is not a PDF file.";

    /// <summary>
    ///     The version assumed when the file header is missing or has no valid version.
    /// </summary>
    private static readonly Version AssumedVersion = new(1, 4);

    /// <summary>
    ///     The problem found with the header of an opened file, which <see cref="Issues"/> reports.
    /// </summary>
    private readonly HeaderReading _header;

    /// <summary>
    ///     The version of a newly created document.
    /// </summary>
    private static readonly Version CreatedVersion = new(1, 7);

    /// <summary>
    ///     The object store of an opened document; <see langword="null"/> for a created document and once the
    ///     document is disposed.
    /// </summary>
    private ObjectStore? _store;

    /// <summary>
    ///     A value indicating whether the document has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    ///     The trailer: the newest trailer of an opened document, or the trailer of a created one.
    /// </summary>
    private readonly PdfDictionary _trailer;

    /// <summary>
    ///     The catalog found when the document was opened or created, used when <c>/Root</c> no longer leads to a
    ///     dictionary.
    /// </summary>
    private readonly PdfDictionary _catalog;

    /// <summary>
    ///     The added and replaced objects and the numbers for new ones.
    /// </summary>
    private readonly ChangeTracker _tracker;

    /// <summary>
    ///     The version from the file header; for a created document, the version its header will be written with.
    /// </summary>
    private Version _headerVersion;

    /// <summary>
    ///     The effective version: the later of the header and catalog versions, or the version set by the caller.
    /// </summary>
    private Version _version;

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
    ///     Initializes a new instance of the <see cref="PdfDocument"/> class for an opened file.
    /// </summary>
    /// <param name="store">The opened object store.</param>
    /// <param name="header">The version read from the file header, with the problem found with the header, if any.</param>
    private PdfDocument(ObjectStore store, HeaderReading header)
    {
        _store = store;
        _trailer = store.Trailer;
        _catalog = store.Catalog;
        _header = header;
        var headerVersion = header.Version;
        _headerVersion = headerVersion;
        _version = ReadCatalogVersion(store) is { } catalogVersion && catalogVersion > headerVersion
            ? catalogVersion
            : headerVersion;
        _revisions = store.Sections
            .Select((section, index) => new PdfRevision(
                index,
                section,
                DefinedObjects(section),
                section.Entries
                    .Where(entry => entry.Key != 0 && entry.Value.Type == CrossReferenceEntryType.Free)
                    .Select(entry => entry.Key)))
            .ToList()
            .AsReadOnly();

        // New objects are numbered past every number the file uses or declares
        _tracker = new ChangeTracker(PreviousSize(store));

        // A catalog made for the top of a page tree is no object of the file: give it a number so that Catalog
        // resolves it and a save writes it, as for a created document
        if (store.CatalogIsSynthetic)
        {
            _trailer[PdfNames.Root] = _tracker.Add(_catalog);
        }
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDocument"/> class for a created document.
    /// </summary>
    /// <param name="trailer">The trailer naming the catalog.</param>
    /// <param name="catalog">The catalog.</param>
    /// <param name="tracker">The tracker holding the catalog and the page tree root.</param>
    private PdfDocument(PdfDictionary trailer, PdfDictionary catalog, ChangeTracker tracker)
    {
        _trailer = trailer;
        _catalog = catalog;
        _tracker = tracker;
        _header = new HeaderReading(CreatedVersion, HeaderProblem.None, string.Empty);
        _headerVersion = CreatedVersion;
        _version = CreatedVersion;
        _revisions = [];
    }

    /// <summary>
    ///     Gets the PDF version written in the file header, for example 1.7 for <c>%PDF-1.7</c>.
    /// </summary>
    /// <remarks>
    ///     A created document has no file yet; its header version is the version a full save writes, which is
    ///     always equal to <see cref="Version"/>. For "the PDF version of this file" read this property;
    ///     <see cref="Version"/> is the version the document conforms to, which can be later than the header when the
    ///     catalog's <c>/Version</c> raises it, and which a caller may set.
    ///     A file whose header is missing or has no valid <c>major.minor</c> version (<c>%PDF-1.</c>) is opened, and
    ///     its header version is assumed to be 1.4; <see cref="Issues"/> then has a
    ///     <see cref="PdfIssueKind.FileStructureRepaired"/> issue with the code
    ///     <see cref="PdfErrorCodes.FormatHeaderMissing"/> or <see cref="PdfErrorCodes.FormatHeaderVersionInvalid"/>.
    /// </remarks>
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
    ///     Gets a value indicating whether the document has a file header that names a valid version, which is also
    ///     <see langword="true"/> for a created document.
    /// </summary>
    /// <remarks>
    ///     When it is <see langword="false"/>, <see cref="HeaderVersion"/> is only the version assumed for the file.
    /// </remarks>
    internal bool HasValidHeader => _header.Problem == HeaderProblem.None;

    /// <summary>
    ///     Gets or sets the PDF version the document conforms to.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         When opened, the version is the catalog's <c>/Version</c> when it is later than the header version,
    ///         which lets an incremental update raise the version (ISO 32000-2 §7.7.2), and otherwise the header
    ///         version. A created document has version 1.7.
    ///     </para>
    ///     <para>
    ///         Setting the version decides what a save writes: a full save writes it in the file header. For an
    ///         opened document, a version later than <see cref="HeaderVersion"/> is also written to the catalog's
    ///         <c>/Version</c>, so that an incremental update, which cannot change the header, raises the version
    ///         too; a version that is not later removes <c>/Version</c> from the catalog. The caller is responsible
    ///         for choosing a version that covers the features the document uses.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown on set when the value is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown on set when the value is not a PDF version: 1.0 to 1.7 or 2.0, with major and minor parts only.
    /// </exception>
    public Version Version
    {
        get
        {
            ThrowIfDisposed();
            return _version;
        }

        set
        {
            ArgumentNullException.ThrowIfNull(value);
            ThrowIfDisposed();
            if (!IsPdfVersion(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The PDF version must be 1.0 to 1.7 or 2.0.");
            }

            // A created document has no header yet; an opened one raises its version through the catalog
            if (_store is null)
            {
                _headerVersion = value;
            }
            else if (value > _headerVersion)
            {
                Catalog[PdfNames.Version] = new PdfName(value.ToString(2));
            }
            else if (Catalog.ContainsKey(PdfNames.Version))
            {
                Catalog.Remove(PdfNames.Version);
            }

            _version = value;
        }
    }

    /// <summary>
    ///     Gets the trailer dictionary of the newest revision (for a cross-reference stream, its dictionary; for a
    ///     repaired document, the trailer assembled by the repair scan; for a created document, a trailer naming
    ///     the catalog).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A save persists the document entries of the trailer (<c>/Root</c>, <c>/Info</c>, and the permanent part
    ///         of <c>/ID</c>) and builds the structural entries (<c>/Size</c>, <c>/Prev</c>, and the others) itself, so
    ///         other trailer keys, and edits to the structural ones, are read-mostly: they describe the file that was
    ///         opened and are not written back. Use it to inspect <c>/ID</c>, <c>/Encrypt</c>, or <c>/Info</c>; use
    ///         <see cref="Catalog"/>, <see cref="Info"/>, and <see cref="SetObject"/> to change the document.
    ///     </para>
    ///     <para>
    ///         The trailer of an earlier revision is <see cref="PdfRevision.Trailer"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfDictionary Trailer
    {
        get
        {
            ThrowIfDisposed();
            return _trailer;
        }
    }

    /// <summary>
    ///     Gets the document catalog: the root of the document's object hierarchy.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The catalog is the dictionary the trailer's <c>/Root</c> leads to, so replacing the catalog object
    ///         with <see cref="SetObject"/> is reflected here; when <c>/Root</c> no longer leads to a dictionary, the
    ///         catalog found when the document was opened is returned.
    ///     </para>
    ///     <para>
    ///         It is the live dictionary: an edit is saved, and it does not refresh a typed read model that was
    ///         already read. The form, the page labels, and the optional content are read once per document instance,
    ///         so after an edit to their entries (<c>/AcroForm</c>, <c>/PageLabels</c>, <c>/OCProperties</c>), save
    ///         and open the result to read the model again. The entries of the
    ///         features that have a builder (<c>/Outlines</c>, <c>/Names</c>, <c>/StructTreeRoot</c>,
    ///         <c>/PageLabels</c>, <c>/Metadata</c>, and <c>/AF</c>) belong to that builder once it is used. Use it for
    ///         the entries PdfKit does not type, for example <c>/OutputIntents</c>, <c>/OpenAction</c>, and
    ///         <c>/DSS</c>; <c>/Lang</c>, <c>/ViewerPreferences</c>, <c>/PageLayout</c>, and <c>/PageMode</c> have typed
    ///         members (<see cref="Language"/>, <see cref="ViewerPreferences"/>, <see cref="PageLayout"/>, and
    ///         <see cref="PageMode"/>) that read and write the catalog live.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a replaced catalog reference cannot be resolved.</exception>
    public PdfDictionary Catalog => Resolve(Trailer.Get(PdfNames.Root)) as PdfDictionary ?? _catalog;

    /// <summary>
    ///     Gets the document information: title, author, dates, and the other entries of the trailer's
    ///     <c>/Info</c> dictionary.
    /// </summary>
    /// <remarks>
    ///     Read on first access. A document without <c>/Info</c> has an empty dictionary and null values; the
    ///     first change, made through a property or directly to <see cref="PdfDocumentInfo.Dictionary"/>, adds the
    ///     dictionary to the document as a new object and names it in the trailer. An information dictionary held
    ///     directly in the trailer (not as a reference) is likewise added as a new object, with its entries, on
    ///     the first change, so that an incremental save writes the change; a full save always writes it as an
    ///     object of its own. After the document is disposed, an instance obtained earlier refuses changes with
    ///     <see cref="ObjectDisposedException"/>.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the information dictionary cannot be loaded.</exception>
    public PdfDocumentInfo Info
    {
        get
        {
            ThrowIfDisposed();
            if (_info is null)
            {
                // An existing dictionary held directly in the trailer is promoted to an object on its first change,
                // so that an incremental save can carry the change; a missing one is added on its first change.
                // Every instance checks that the document is still open before a change
                var entry = _trailer.Get(PdfNames.Info);
                var existing = Resolve(entry) as PdfDictionary;
                _info = existing switch
                {
                    null => new PdfDocumentInfo([], this, AttachInformation, ThrowIfDisposed),
                    _ when entry is PdfDictionary => new PdfDocumentInfo(existing, this, AttachInformation, ThrowIfDisposed),
                    _ => new PdfDocumentInfo(existing, this, ensureOpen: ThrowIfDisposed),
                };
            }

            return _info;
        }
    }

    /// <summary>
    ///     Gets the pages in document order.
    /// </summary>
    /// <remarks>
    ///     The page tree is walked on first access (see <see cref="PdfPage"/> for the inherited attributes). A
    ///     damaged tree is read as far as it makes sense and never makes this property throw: kids that are not
    ///     dictionaries or cannot be loaded are skipped, a node reached twice is visited once, a branch nested deeper
    ///     than 64 levels (or than the stack allows) is pruned, a missing or unreadable page tree gives no pages, and
    ///     <c>/Count</c> is not trusted. What was skipped is reported in <see cref="Issues"/>, so a caller that must
    ///     not accept a damaged document checks that list (or calls <see cref="ValidatePages"/>) instead of catching an
    ///     exception. Replacing an object with <see cref="SetObject"/> discards the list, so that it is walked again
    ///     on the next access.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfPage> Pages
    {
        get
        {
            ThrowIfDisposed();
            return _pages ??= BuildPages();
        }
    }

    /// <summary>
    ///     Gets the number of pages, which is the number of pages in <see cref="Pages"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public int PageCount => Pages.Count;

    /// <summary>
    ///     Gets the revisions of the file, oldest first: the original file and each incremental update.
    /// </summary>
    /// <remarks>
    ///     Built from the cross-reference sections when the document is opened. A repaired document has no
    ///     reliable sections and therefore no revisions, and neither has a created document. Saving does not add
    ///     revisions to the document in memory; the saved file reports them when it is opened.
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
    ///     Gets a value indicating whether the document is encrypted; always <see langword="false"/> for a created
    ///     document.
    /// </summary>
    /// <remarks>
    ///     A document whose trailer names an encryption dictionary that cannot be read is encrypted too: it opens, with a
    ///     <see cref="PdfIssueKind.EncryptionUnreadable"/> issue in <see cref="Issues"/>, but <see cref="Encryption"/> is
    ///     <see langword="null"/>, its strings are returned as stored (they may be ciphertext), the streams that need
    ///     decryption cannot be read, and it cannot be saved.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsEncrypted
    {
        get
        {
            ThrowIfDisposed();
            return _store?.IsEncrypted ?? false;
        }
    }

    /// <summary>
    ///     Gets the encryption details of the document: the security handler, algorithm, crypt filters, permissions,
    ///     and the credential that opened it; <see langword="null"/> when the document is not encrypted, when its
    ///     encryption dictionary could not be read (<see cref="IsEncrypted"/> is then <see langword="true"/>), and
    ///     always for a created document.
    /// </summary>
    /// <remarks>
    ///     Permissions are reported and not enforced. The value describes the file as opened: saving with
    ///     <see cref="PdfSaveOptions.RemoveEncryption"/> writes a decrypted copy and does not change it.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfEncryptionInfo? Encryption
    {
        get
        {
            ThrowIfDisposed();
            return _store?.Encryption;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the document had to be repaired: its cross-reference data was rebuilt
    ///     by scanning the file, or an object was found by scanning because its cross-reference entry was wrong.
    /// </summary>
    /// <remarks>
    ///     The second case is discovered when the object is loaded, so the value can change from
    ///     <see langword="false"/> to <see langword="true"/> after the document is opened. Always
    ///     <see langword="false"/> for a created document.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsRepaired
    {
        get
        {
            ThrowIfDisposed();
            return _store?.IsRepaired ?? false;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether an opened file stores objects compressed in object streams, according to its
    ///     cross-reference data; always <see langword="false"/> for a created document.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal bool HasObjectStreams
    {
        get
        {
            ThrowIfDisposed();
            return _store?.HasCompressedObjects ?? false;
        }
    }

    /// <summary>
    ///     Creates a new, empty document: version 1.7, a catalog, and a page tree without pages.
    /// </summary>
    /// <remarks>
    ///     The catalog is object 1 (<c>/Type /Catalog /Pages 2 0 R</c>) and the page tree root object 2
    ///     (<c>/Type /Pages /Kids [] /Count 0</c>); the trailer names the catalog. There is no document
    ///     information until a property of <see cref="Info"/> is set. A created document has no original file, so
    ///     it can only be saved in full; it has no revisions and is neither encrypted nor repaired.
    /// </remarks>
    /// <returns>The new document; dispose it when done.</returns>
    public static PdfDocument Create()
    {
        // The catalog and the empty page tree root, as the first two objects
        var tracker = new ChangeTracker(1);
        var catalog = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog };
        var catalogReference = tracker.Add(catalog);
        var pages = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Pages,
            [PdfNames.Kids] = new PdfArray(),
            [PdfNames.Count] = new PdfInteger(0),
        };
        catalog[PdfNames.Pages] = tracker.Add(pages);

        // The trailer names the catalog; the writers build the structural entries
        var trailer = new PdfDictionary { [PdfNames.Root] = catalogReference };
        return new PdfDocument(trailer, catalog, tracker);
    }

    /// <summary>
    ///     Opens a document from a stream.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The stream is read from its current position to its end into memory, so it may be closed as soon as
    ///         this method returns. The document never closes or disposes the stream; the caller keeps ownership.
    ///     </para>
    ///     <para>
    ///         With <see cref="PdfOpenOptions.ShareMemoryStreamBuffer"/> and a <see cref="MemoryStream"/> whose buffer
    ///         is publicly visible (<see cref="MemoryStream.TryGetBuffer"/> succeeds, which is the case for a stream
    ///         created without a byte array or with <c>publiclyVisible: true</c>), the document reads the bytes from
    ///         the stream's current position to its end <b>in place, without copying</b>, which saves a copy of the
    ///         whole file for large documents. Ownership then works like
    ///         <see cref="Open(ReadOnlyMemory{byte}, string?, PdfOpenOptions?)"/>: the caller must not write to the
    ///         stream, change its length, or otherwise modify its buffer for as long as the document (or anything
    ///         read from it) is in use. The caller may close the stream, and its position is left unchanged. Any
    ///         other stream, or a <see cref="MemoryStream"/> whose buffer is not visible, is copied as usual.
    ///     </para>
    /// </remarks>
    /// <param name="stream">The stream holding the PDF file; must be readable.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none. A password given for a document that is not encrypted is ignored (see <see cref="Encryption"/> to learn whether it was encrypted and which password opened it).</param>
    /// <param name="options">The options, or null for <see cref="PdfOpenOptions.Default"/>.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public static PdfDocument Open(Stream stream, string? password = null, PdfOpenOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        options ??= PdfOpenOptions.Default;
        if (options.ShareMemoryStreamBuffer &&
            stream is MemoryStream { CanRead: true } memory &&
            memory.TryGetBuffer(out var segment))
        {
            // Read from the current position to the end of the stream, in place
            var start = (int)Math.Min(memory.Position, memory.Length);
            return Open(new ReadOnlyMemory<byte>(segment.Array!, segment.Offset + start, (int)memory.Length - start), password, options);
        }

        return Open(CopyToMemory(stream), password, options);
    }

    /// <summary>
    ///     Opens a document from a file.
    /// </summary>
    /// <remarks>
    ///     The whole file is read into memory and closed before this method returns, so the file is not locked
    ///     while the document is in use.
    /// </remarks>
    /// <param name="path">The path of the PDF file.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none. A password given for a document that is not encrypted is ignored (see <see cref="Encryption"/> to learn whether it was encrypted and which password opened it).</param>
    /// <param name="options">The options, or null for <see cref="PdfOpenOptions.Default"/>.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be read, for example because it does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when access to the file is denied.</exception>
    /// <exception cref="PdfFormatException">Thrown when the file cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public static PdfDocument Open(string path, string? password = null, PdfOpenOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Open(new ReadOnlyMemory<byte>(File.ReadAllBytes(path)), password, options);
    }

    /// <summary>
    ///     Opens a document from memory (a <c>byte[]</c> converts implicitly).
    /// </summary>
    /// <remarks>
    ///     The memory is used without copying, so it must not be modified while the document is in use. Several
    ///     documents may share the same memory. With <see cref="PdfOpenOptions.ValidatePages"/> the document is
    ///     checked with <see cref="ValidatePages"/> before it is returned. A file whose <c>%PDF-</c> header is missing
    ///     or has no valid version is opened when its objects lead to a catalog with a page tree: the version is then
    ///     assumed to be 1.4 and <see cref="Issues"/> reports it. Data that has no header and no such structure (another
    ///     file format, random bytes, empty data) is not a PDF file and is refused.
    /// </remarks>
    /// <param name="data">The PDF file data.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none. A password given for a document that is not encrypted is ignored (see <see cref="Encryption"/> to learn whether it was encrypted and which password opened it).</param>
    /// <param name="options">The options, or null for <see cref="PdfOpenOptions.Default"/>.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data has no <c>%PDF-</c> header in its first 1024 bytes and its objects do not lead to a
    ///     catalog with a page tree, or, with a header, neither its
    ///     cross-reference data nor a scan of the file leads to a catalog dictionary.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public static PdfDocument Open(ReadOnlyMemory<byte> data, string? password = null, PdfOpenOptions? options = null)
    {
        options ??= PdfOpenOptions.Default;
        return Validate(OpenWithLimits(data, password, options.GetLimits()), options);
    }

    /// <summary>
    ///     Loads an indirect object.
    /// </summary>
    /// <remarks>
    ///     This is the <see cref="IPdfObjectResolver.GetObject"/> member of the document, so the document can be passed
    ///     wherever a resolver is expected (<c>stream.Decode(document)</c>, <c>dictionary.Get&lt;T&gt;(key, document)</c>).
    ///     An object added with <see cref="AddObject"/> or set with <see cref="SetObject"/> takes precedence over
    ///     the object with the same number in the file. The instance is the document's own: an edit made to a
    ///     returned array or dictionary is saved, and an object of this document must not be added to another one.
    /// </remarks>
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
    public PdfObject GetObject(PdfObjectId id)
    {
        ThrowIfDisposed();
        return _tracker.TryGet(id, out var value)
            ? value
            : _store?.GetObject(id) ?? PdfNull.Instance;
    }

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
        _disposed = true;
        _tracker.Close();
        _store = null;
        _pages = null;
        _info = null;
        _optionalContent = null;
        DiscardPageIssues();
    }

    /// <summary>
    ///     Reads the rest of a stream into memory.
    /// </summary>
    /// <param name="stream">The stream holding the PDF file; must be readable.</param>
    /// <returns>The bytes from the stream's current position to its end.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    private static ReadOnlyMemory<byte> CopyToMemory(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream must be readable.", nameof(stream));
        }

        // Copy the rest of the stream; the caller keeps ownership of the stream itself
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return new ReadOnlyMemory<byte>(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    ///     Opens a document from memory with chosen resource limits.
    /// </summary>
    /// <param name="data">The PDF file data.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <param name="limits">The resource limits of the document's object model.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data has no <c>%PDF-</c> header in its first 1024 bytes and its objects do not lead to a
    ///     catalog with a page tree, or, with a header, neither its
    ///     cross-reference data nor a scan of the file leads to a catalog dictionary, or a limit is exceeded.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    private static PdfDocument OpenWithLimits(ReadOnlyMemory<byte> data, string? password, ObjectStore.Limits limits)
    {
        var header = ReadHeader(data.Span);
        try
        {
            // A missing or damaged header is tolerated, but a file with no header is only taken for a PDF when
            // its objects lead to a catalog with a page tree (a file of another format, random bytes, and empty
            // data do not), so a header-less failure is reported as "not a PDF file", as it always was
            ObjectStore store;
            try
            {
                store = ObjectStore.Open(data, password, limits);
            }
            catch (Exception exception) when (header.Problem == HeaderProblem.Missing && IsNotAPdfFailure(exception))
            {
                throw new PdfFormatException(NotAPdfMessage, exception);
            }

            if (header.Problem == HeaderProblem.Missing && !store.RootHasPages)
            {
                throw new PdfFormatException(NotAPdfMessage);
            }

            return new PdfDocument(store, header);
        }
        catch (Exception exception) when (ObjectStore.IsUnexpectedFailure(exception))
        {
            throw new PdfFormatException("The data cannot be read as a PDF document.", exception);
        }
    }

    /// <summary>
    ///     Determines whether a failure to open a file that has no <c>%PDF-</c> header shows that the data is not a
    ///     PDF file.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>
    ///     <see langword="false"/> for a password or unsupported-feature failure (the data is a PDF) and for a spent
    ///     limit (a budget, not damage); <see langword="true"/> for the other failures of the parsing code.
    /// </returns>
    private static bool IsNotAPdfFailure(Exception exception) => exception switch
    {
        PdfPasswordException or PdfUnsupportedFeatureException => false,
        PdfFormatException format => !format.Code.StartsWith("limit.", StringComparison.Ordinal),
        _ => ObjectStore.IsUnexpectedFailure(exception),
    };

    /// <summary>
    ///     Reads the version from the <c>%PDF-</c> header.
    /// </summary>
    /// <remarks>
    ///     A header that is missing, or has no <c>major.minor</c> version, does not stop the file from being read: the
    ///     version is then <see cref="AssumedVersion"/> and the problem is reported in <see cref="Issues"/>.
    /// </remarks>
    /// <param name="data">The file data.</param>
    /// <returns>The header version (or the assumed one) with the problem found, if any.</returns>
    private static HeaderReading ReadHeader(ReadOnlySpan<byte> data)
    {
        var offset = CrossReferenceReader.FindHeaderOffset(data);
        if (offset < 0)
        {
            return new HeaderReading(AssumedVersion, HeaderProblem.Missing, string.Empty);
        }

        // The version is the digits, a period, and digits that follow the marker
        var start = offset + HeaderMarker.Length;
        var end = start;
        while (end < data.Length && end - start < 16 && (char.IsAsciiDigit((char)data[end]) || data[end] == (byte)'.'))
        {
            end++;
        }

        // The text found is the whole of the header line, limited, for the issue
        var lineEnd = start;
        while (lineEnd < data.Length && lineEnd - start < 16 && data[lineEnd] is not ((byte)'\r' or (byte)'\n') && data[lineEnd] >= 0x20 && data[lineEnd] < 0x7F)
        {
            lineEnd++;
        }

        var text = System.Text.Encoding.ASCII.GetString(data[start..end]);
        return TryParseVersion(text, out var version)
            ? new HeaderReading(version, HeaderProblem.None, text)
            : new HeaderReading(AssumedVersion, HeaderProblem.InvalidVersion, "%PDF-" + System.Text.Encoding.ASCII.GetString(data[start..lineEnd]));
    }

    /// <summary>
    ///     What was found when the <c>%PDF-</c> header was read.
    /// </summary>
    private enum HeaderProblem
    {
        /// <summary>The header names a valid version.</summary>
        None,

        /// <summary>There is no <c>%PDF-</c> marker in the first 1024 bytes.</summary>
        Missing,

        /// <summary>The marker has no valid <c>major.minor</c> version after it.</summary>
        InvalidVersion,
    }

    /// <summary>
    ///     The result of reading the header: the version to use, the problem found, and the text found.
    /// </summary>
    /// <param name="Version">The header version, or <see cref="AssumedVersion"/> when there is a problem.</param>
    /// <param name="Problem">What was wrong with the header, if anything.</param>
    /// <param name="Text">The header text found (at most 16 characters after the marker); empty when there is none.</param>
    private readonly record struct HeaderReading(Version Version, HeaderProblem Problem, string Text);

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
            value = store.Resolve(store.Catalog.Get(PdfNames.Version));
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // A damaged version entry is ignored like an invalid one
            return null;
        }

        return value is PdfName name && TryParseVersion(name.Value, out var version) ? version : null;
    }

    /// <summary>
    ///     Determines whether a version is one a PDF document may carry.
    /// </summary>
    /// <param name="value">The version to check.</param>
    /// <returns>
    ///     <see langword="true"/> for 1.0 to 1.7 or 2.0 with major and minor parts only (no build or revision).
    /// </returns>
    private static bool IsPdfVersion(Version value)
    {
        // Only major and minor parts are meaningful in a PDF version
        if (value.Build >= 0 || value.Revision >= 0)
        {
            return false;
        }

        return value.Major switch
        {
            1 => value.Minor is >= 0 and <= 7,
            2 => value.Minor == 0,
            _ => false,
        };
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
    ///     Lists the identities a cross-reference section marks in use, for <see cref="PdfRevision.DefinedObjects"/>.
    /// </summary>
    /// <remarks>
    ///     Uncompressed entries keep their generation; compressed entries always have generation 0 (ISO 32000-2
    ///     §7.5.8.3). Object 0 is the head of the free list and never an object.
    /// </remarks>
    /// <param name="section">The section.</param>
    /// <returns>The identities, in the section's order.</returns>
    private static IEnumerable<PdfObjectId> DefinedObjects(CrossReferenceSection section) =>
        section.Entries
            .Where(entry => entry.Key != 0 && entry.Value.Type != CrossReferenceEntryType.Free)
            .Select(entry => new PdfObjectId(
                entry.Key,
                entry.Value.Type == CrossReferenceEntryType.InUse ? entry.Value.Generation : 0));

    /// <summary>
    ///     Computes one more than the highest object number an opened file uses or declares: the larger of its
    ///     trailer's <c>/Size</c> and the highest number in its cross-reference table plus one, and at least 1.
    /// </summary>
    /// <remarks>
    ///     Computed as a <see cref="long"/> so that a file using object number <see cref="int.MaxValue"/> yields a
    ///     value past it rather than wrapping to a negative number; the declared <c>/Size</c> is clamped to one
    ///     past <see cref="int.MaxValue"/>. A value past <see cref="int.MaxValue"/> leaves no number to allocate,
    ///     so additions and incremental updates that need one are refused.
    /// </remarks>
    /// <param name="store">The object store.</param>
    /// <returns>The first object number that is free in every revision of the file.</returns>
    private static long PreviousSize(ObjectStore store)
    {
        var declared = store.Trailer.Get(PdfNames.Size) is PdfInteger { Value: > 0 } size
            ? Math.Min(size.Value, (long)int.MaxValue + 1)
            : 0L;
        return Math.Max(Math.Max(declared, store.HighestObjectNumber + 1L), 1L);
    }

    /// <summary>
    ///     Throws when the document has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    /// <summary>
    ///     Adds an information dictionary to the document as a new object and names it in the trailer.
    /// </summary>
    /// <param name="dictionary">The information dictionary: a new one, or the one held directly in the trailer.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void AttachInformation(PdfDictionary dictionary) => _trailer[PdfNames.Info] = AddObject(dictionary);
}
